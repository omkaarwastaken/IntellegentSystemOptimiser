using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.Json;

namespace UtilitySuite.Remote;

// Why the other PC said no. Sent as a word rather than a sentence, so the main PC can explain it in its own way.
public static class Refusals
{
    public const string NotAdded = "not-added";
    public const string Paused = "paused";
    public const string NoCode = "no-code";
    public const string WrongCode = "wrong-code";
    public const string OtherVersion = "other-version";
}

public sealed class RefusedException(string reason) : Exception($"The other PC refused: {reason}")
{
    public string Reason { get; } = reason;
}

// Somebody else answered at the address where the PC used to be.
public sealed class WrongPcException() : Exception("A different PC answered.");

// The main PC's side of a connection. Several jobs can be under way at once.
public sealed class PcConnection : IDisposable
{
    private static readonly TimeSpan OpenLimit = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan AddressLimit = TimeSpan.FromSeconds(4);

    private readonly MessageStream _messages;
    private readonly ConcurrentDictionary<int, Waiting> _waiting = new();
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _lastId;

    private sealed record Waiting(TaskCompletionSource<Message> Answer, IProgress<string>? Progress);

    private PcConnection(MessageStream messages, string name, string fingerprint)
    {
        _messages = messages;
        Name = name;
        Fingerprint = fingerprint;
        _ = ReadAsync();
    }

    public string Name { get; }

    public string Fingerprint { get; }

    // Finishes when the connection is gone, for whatever reason.
    public Task Closed => _closed.Task;

    // Connects to a PC that was added before.
    public static Task<PcConnection> OpenAsync(PcIdentity me, string address, int port, string fingerprint, CancellationToken cancel = default) =>
        StartAsync(me, address, port, fingerprint, code: null, cancel);

    // Adds a PC, using the code it's showing.
    public static Task<PcConnection> PairAsync(PcIdentity me, string address, int port, string code, CancellationToken cancel = default) =>
        StartAsync(me, address, port, expected: null, code, cancel);

    public static void KeepAlive(Socket socket)
    {
        // Notice within about half a minute when the other PC is switched off or leaves the network.
        socket.NoDelay = true;
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 15);
        socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 5);
        socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, 3);
    }

    // Throws an IOException if the connection is lost before the answer comes. The job may still be carried out.
    public async Task<Message> AskAsync(string job, object? data = null, IProgress<string>? progress = null)
    {
        var id = Interlocked.Increment(ref _lastId);
        var waiting = new Waiting(new TaskCompletionSource<Message>(TaskCreationOptions.RunContinuationsAsynchronously), progress);
        _waiting[id] = waiting;

        try
        {
            // Checked after joining the list, so a connection that closes right now still ends the wait.
            if (_closed.Task.IsCompleted) throw new IOException("The connection is closed.");

            try { await _messages.SendAsync(new Message(id, job, data == null ? null : JsonSerializer.SerializeToElement(data))); }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException) { throw new IOException("The connection is closed.", ex); }

            return await waiting.Answer.Task;
        }
        finally
        {
            _waiting.TryRemove(id, out _);
        }
    }

    public void Dispose() => _messages.Dispose();

    private static async Task<PcConnection> StartAsync(PcIdentity me, string address, int port, string? expected, string? code, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(OpenLimit);

        var network = await ReachAsync(address, port, limit.Token);
        MessageStream? messages = null;
        try
        {
            var (secure, fingerprint) = await SecureLink.AsMainAsync(network.GetStream(), me, limit.Token);
            messages = new MessageStream(secure);

            // Before anything is said: is this the PC we know?
            if (expected != null && fingerprint != expected) throw new WrongPcException();

            await messages.SendAsync(Message.With(0, nameof(Hello), new Hello(SecureLink.Version, RemoteStore.CleanName(Environment.MachineName), code != null)), limit.Token);

            byte[]? expectedProof = null;
            if (code != null)
            {
                var salt = (await NextAsync<Prove>(messages, limit.Token)).Salt;
                if (salt is not { Length: PairingCode.SaltLength }) throw new InvalidDataException("The other PC's question made no sense.");

                var mine = await Task.Run(() => PairingCode.Prove(code, salt, byMainPc: true, me.Fingerprint, fingerprint), limit.Token);
                expectedProof = await Task.Run(() => PairingCode.Prove(code, salt, byMainPc: false, me.Fingerprint, fingerprint), limit.Token);
                await messages.SendAsync(Message.With(0, nameof(Proof), new Proof(mine)), limit.Token);
            }

            var welcome = await NextAsync<Welcome>(messages, limit.Token);

            // The other PC must know the code as well. Otherwise anything that says "welcome" could pose as it.
            if (expectedProof != null && !PairingCode.Matches(expectedProof, welcome.Proof)) throw new RefusedException(Refusals.WrongCode);

            return new PcConnection(messages, RemoteStore.CleanName(welcome.Name), fingerprint);
        }
        catch (Exception ex)
        {
            messages?.Dispose();
            network.Dispose();

            if (ex is OperationCanceledException && !cancel.IsCancellationRequested) throw new IOException("The other PC didn't answer in time.", ex);
            if (ex is AuthenticationException or InvalidDataException or JsonException) throw new IOException("The other PC's answer made no sense.", ex);
            throw;
        }
    }

    private static async Task<T> NextAsync<T>(MessageStream messages, CancellationToken cancel)
    {
        var message = await messages.ReceiveAsync(SecureLink.LargestGreeting, cancel) ?? throw new IOException("The other PC closed the connection.");
        if (message.Kind == nameof(Refused)) throw new RefusedException(message.Read<Refused>().Reason);
        return message.Kind == typeof(T).Name ? message.Read<T>() : throw new InvalidDataException("The other PC said something unexpected.");
    }

    // A name can stand for several addresses, and not all of them work from here.
    private static async Task<TcpClient> ReachAsync(string address, int port, CancellationToken cancel)
    {
        Exception? problem = null;
        foreach (var candidate in (await Dns.GetHostAddressesAsync(address, cancel)).OrderBy(ip => ip.AddressFamily != AddressFamily.InterNetwork))
        {
            var client = new TcpClient(candidate.AddressFamily);
            try
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                limit.CancelAfter(AddressLimit);
                await client.ConnectAsync(candidate, port, limit.Token);
                KeepAlive(client.Client);
                return client;
            }
            catch (Exception ex) when (ex is SocketException || (ex is OperationCanceledException && !cancel.IsCancellationRequested))
            {
                client.Dispose();
                problem = ex;
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        throw new IOException("The other PC couldn't be reached.", problem);
    }

    private async Task ReadAsync()
    {
        try
        {
            while (await _messages.ReceiveAsync(SecureLink.LargestAnswer) is { } message)
            {
                if (!_waiting.TryGetValue(message.Id, out var waiting)) continue;

                if (message.Kind == Answers.Progress) waiting.Progress?.Report(message.Read<string>());
                else waiting.Answer.TrySetResult(message);
            }
        }
        catch
        {
            // Lost, or it sent something that makes no sense. Either way this connection is over.
        }

        _closed.TrySetResult();
        _messages.Dispose();
        foreach (var waiting in _waiting.Values) waiting.Answer.TrySetException(new IOException("The connection was lost."));
    }
}
