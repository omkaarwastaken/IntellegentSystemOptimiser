using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using UtilitySuite.Services;

namespace UtilitySuite.Remote;

// Runs on a PC that's being looked after, once its user has switched that on. Lets in the main PCs it was paired with,
// and nobody else.
public sealed class HelperHost(RemoteStore store, Pc pc, IPAddress listenOn, int port = RemoteStore.DefaultPort) : IDisposable
{
    private const int MostNewcomers = 8;
    private const int WrongTriesAllowed = 5;

    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _newcomers = new(MostNewcomers);
    private readonly SemaphoreSlim _pairing = new(1);
    private readonly SemaphoreSlim _changing = new(1);
    private readonly List<HelperSession> _sessions = [];
    private readonly Lock _lock = new();

    private TcpListener? _listener;
    private UdpClient? _finder;
    private string? _code;
    private DateTime _codeExpires;
    private int _wrongTries;

    // How long a new connection may take to say who it is.
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(20);

    public TimeSpan CodeLifetime { get; init; } = TimeSpan.FromMinutes(10);

    public int Port { get; private set; }

    // While paused, nobody can connect. It lasts until the user allows it again or restarts the PC.
    public bool IsPaused { get; private set; }

    // What a main PC is having changed here right now, or null.
    public string? Activity { get; private set; }

    // May be raised on any thread.
    public event Action? Changed;

    public IReadOnlyList<string> ConnectedMainPcs
    {
        get { lock (_lock) return _sessions.Select(session => session.MainPc.Name).Distinct().ToList(); }
    }

    // The code to type into the main PC, or null if no code is being shown. Replaces itself when it runs out.
    public string? Code
    {
        get
        {
            lock (_lock)
            {
                if (_code != null && DateTime.UtcNow >= _codeExpires) MakeCode();
                return _code;
            }
        }
    }

    public void Start()
    {
        _listener = new TcpListener(listenOn, port);
        if (listenOn.Equals(IPAddress.IPv6Any)) _listener.Server.DualMode = true; // older addresses too
        _listener.Server.ExclusiveAddressUse = true;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _finder = new UdpClient(new IPEndPoint(listenOn.Equals(IPAddress.IPv6Any) ? IPAddress.Any : listenOn, Port));

        _ = AcceptAsync(_listener);
        _ = Discovery.AnswerAsync(_finder, RemoteStore.CleanName(Environment.MachineName), store.Identity.Fingerprint, _stop.Token);
    }

    public void ShowCode()
    {
        lock (_lock) MakeCode();
        Changed?.Invoke();
    }

    public void HideCode()
    {
        lock (_lock) _code = null;
        Changed?.Invoke();
    }

    public void Pause()
    {
        lock (_lock)
        {
            IsPaused = true;
            _code = null;
        }

        CloseSessions(_ => true);
        Changed?.Invoke();
    }

    public void Resume()
    {
        IsPaused = false;
        Changed?.Invoke();
    }

    // Stops a main PC from ever connecting again, unless it's added again.
    public void Forget(AllowedPc mainPc)
    {
        store.Forbid(mainPc);
        CloseSessions(session => session.MainPc.Fingerprint == mainPc.Fingerprint);
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener?.Stop();
        _finder?.Dispose();
        CloseSessions(_ => true);
    }

    // Two changes at once could get in each other's way, so they take turns. Looking needs no turn.
    internal async Task<T> ChangeAsync<T>(string activity, Func<Task<T>> change)
    {
        await _changing.WaitAsync();
        try
        {
            Activity = activity;
            Changed?.Invoke();
            return await change();
        }
        finally
        {
            Activity = null;
            _changing.Release();
            Changed?.Invoke();
        }
    }

    private void MakeCode()
    {
        _code = PairingCode.New();
        _codeExpires = DateTime.UtcNow + CodeLifetime;
        _wrongTries = 0;
    }

    private async Task AcceptAsync(TcpListener listener)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(_stop.Token);
                _ = Task.Run(() => ServeAsync(client));
            }
            catch (SocketException)
            {
                await Task.Delay(100); // that one gave up before we got to it
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            HelperSession? session = null;
            try
            {
                // A stranger can knock, but only a few at a time and not for long.
                if (!_newcomers.Wait(0)) return;
                try
                {
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                    limit.CancelAfter(Patience);
                    session = await GreetAsync(client, limit.Token);
                }
                finally
                {
                    _newcomers.Release();
                }

                if (session == null) return;

                // Checked together with joining the list, so a pause or removal at this very moment can't miss it.
                lock (_lock)
                {
                    if (IsPaused || _stop.IsCancellationRequested || store.FindAllowed(session.MainPc.Fingerprint) == null) return;
                    _sessions.Add(session);
                }

                Changed?.Invoke();
                await session.RunAsync();
            }
            catch
            {
                // Whatever went wrong, it only concerns this one connection.
            }
            finally
            {
                if (session != null)
                {
                    session.Dispose();
                    lock (_lock) _sessions.Remove(session);
                    Changed?.Invoke();
                }
            }
        }
    }

    // Finds out who's there. Null if they aren't welcome.
    private async Task<HelperSession?> GreetAsync(TcpClient client, CancellationToken cancel)
    {
        PcConnection.KeepAlive(client.Client);
        var (secure, fingerprint) = await SecureLink.AsHelperAsync(client.GetStream(), store.Identity, cancel);
        var messages = new MessageStream(secure);
        HelperSession? session = null;

        try
        {
            if (await messages.ReceiveAsync(SecureLink.LargestGreeting, cancel) is not { Kind: nameof(Hello) } first) return null;
            var hello = first.Read<Hello>();
            var mainPc = new AllowedPc(RemoteStore.CleanName(hello.Name), fingerprint);

            byte[]? proof = null;
            var refusal = hello.Version != SecureLink.Version ? Refusals.OtherVersion
                : IsPaused ? Refusals.Paused
                : null;

            if (refusal == null && hello.WantsToPair) (refusal, proof) = await PairAsync(messages, mainPc, cancel);
            else if (refusal == null && store.FindAllowed(fingerprint) == null) refusal = Refusals.NotAdded;

            if (refusal != null)
            {
                await messages.SendAsync(Message.With(0, nameof(Refused), new Refused(refusal)), cancel);
                return null;
            }

            await messages.SendAsync(Message.With(0, nameof(Welcome), new Welcome(RemoteStore.CleanName(Environment.MachineName), proof)), cancel);
            return session = new HelperSession(this, pc, messages, mainPc);
        }
        finally
        {
            if (session == null) messages.Dispose();
        }
    }

    private async Task<(string? Refusal, byte[]? Proof)> PairAsync(MessageStream messages, AllowedPc mainPc, CancellationToken cancel)
    {
        if (Code == null) return (Refusals.NoCode, null);

        // One at a time, so that many tries at once still count one by one.
        await _pairing.WaitAsync(cancel);
        try
        {
            if (Code is not { } code) return (Refusals.NoCode, null);

            var salt = RandomNumberGenerator.GetBytes(PairingCode.SaltLength);
            await messages.SendAsync(Message.With(0, nameof(Prove), new Prove(salt)), cancel);
            if (await messages.ReceiveAsync(SecureLink.LargestGreeting, cancel) is not { Kind: nameof(Proof) } reply) return (Refusals.WrongCode, null);

            var mine = store.Identity.Fingerprint;
            var expected = await Task.Run(() => PairingCode.Prove(code, salt, byMainPc: true, mainPc.Fingerprint, mine), cancel);
            var isRight = PairingCode.Matches(expected, reply.Read<Proof>().Value);

            lock (_lock)
            {
                // It may have run out, or been hidden, while we were waiting.
                if (_code != code || DateTime.UtcNow >= _codeExpires) return (Refusals.NoCode, null);

                if (isRight) _code = null; // each code works once
                else if (++_wrongTries >= WrongTriesAllowed) MakeCode();
            }

            if (!isRight) return (Refusals.WrongCode, null);

            var proof = await Task.Run(() => PairingCode.Prove(code, salt, byMainPc: false, mainPc.Fingerprint, mine), cancel);
            store.Allow(mainPc);
            return (null, proof);
        }
        finally
        {
            _pairing.Release();
            Changed?.Invoke();
        }
    }

    private void CloseSessions(Func<HelperSession, bool> which)
    {
        List<HelperSession> closing;
        lock (_lock) closing = _sessions.Where(which).ToList();
        foreach (var session in closing) session.Dispose();
    }
}
