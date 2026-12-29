using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace UtilitySuite.Remote;

public sealed record FoundPc(string Name, string Fingerprint, string Address);

// Finds PCs on the same network whose helper is switched on, so nobody has to know what an address is. This is only a
// way to find them. What an answer says is never trusted: the connection itself proves who is there.
public static class Discovery
{
    private const string Question = "Utility Suite: who can be looked after?";

    private sealed record Answer(string App, string Name, string Fingerprint);

    public static async Task<List<FoundPc>> FindAsync(int port, TimeSpan wait, CancellationToken cancel = default)
    {
        var found = await AskEverywhereAsync([(Encoding.ASCII.GetBytes(Question), new IPEndPoint(IPAddress.Broadcast, port))], Read, wait, cancel);
        return found.DistinctBy(pc => pc.Fingerprint).OrderBy(pc => pc.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        static FoundPc? Read(UdpClient socket, UdpReceiveResult received) => ReadAnswer(received.Buffer) is { } answer
            ? new FoundPc(RemoteStore.CleanName(answer.Name), answer.Fingerprint, received.RemoteEndPoint.Address.ToString())
            : null;
    }

    // Collects whatever "read" can make of the answers. A PC can be on several networks at once, for example Wi-Fi and a
    // cable, so this asks on each of them.
    internal static async Task<List<T>> AskEverywhereAsync<T>(
        (byte[] Question, IPEndPoint To)[] questions, Func<UdpClient, UdpReceiveResult, T?> read, TimeSpan wait, CancellationToken cancel) where T : class
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(wait);

        var answers = await Task.WhenAll(LocalAddresses().Select(address => AskAsync(address, questions, read, limit.Token)));
        cancel.ThrowIfCancellationRequested();
        return answers.SelectMany(found => found).ToList();
    }

    // Answers the question until cancelled.
    public static async Task AnswerAsync(UdpClient socket, string name, string fingerprint, CancellationToken cancel)
    {
        var answer = JsonSerializer.SerializeToUtf8Bytes(new Answer(nameof(UtilitySuite), name, fingerprint));
        while (!cancel.IsCancellationRequested)
        {
            try
            {
                var received = await socket.ReceiveAsync(cancel);
                if (received.Buffer.AsSpan().SequenceEqual(Encoding.ASCII.GetBytes(Question))) await socket.SendAsync(answer, received.RemoteEndPoint, cancel);
            }
            catch (SocketException)
            {
                // Whoever asked has gone. Windows reports that here, on the next read.
                await Task.Delay(50, CancellationToken.None);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private static IEnumerable<IPAddress> LocalAddresses() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(network => network.OperationalStatus == OperationalStatus.Up)
        .SelectMany(network => network.GetIPProperties().UnicastAddresses)
        .Select(address => address.Address)
        .Where(address => address.AddressFamily == AddressFamily.InterNetwork);

    private static async Task<List<T>> AskAsync<T>(
        IPAddress from, (byte[] Question, IPEndPoint To)[] questions, Func<UdpClient, UdpReceiveResult, T?> read, CancellationToken cancel) where T : class
    {
        var found = new List<T>();
        try
        {
            using var socket = new UdpClient(new IPEndPoint(from, 0)) { EnableBroadcast = true };
            socket.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, from.GetAddressBytes());

            // Wi-Fi often loses a message like this, so ask a few times.
            var asking = Task.Run(async () =>
            {
                for (var i = 0; i < 3; i++)
                {
                    foreach (var (question, to) in questions)
                    {
                        try { await socket.SendAsync(question, IPAddress.IsLoopback(from) ? new IPEndPoint(from, to.Port) : to, cancel); }
                        catch (SocketException) { /* not possible on this network, but another question may be */ }
                    }

                    await Task.Delay(400, cancel);
                }
            }, cancel);

            while (true)
            {
                try
                {
                    var received = await socket.ReceiveAsync(cancel);
                    if (read(socket, received) is { } answer) found.Add(answer);
                    if (found.Count >= 200) return found;
                }
                catch (SocketException) when (!cancel.IsCancellationRequested)
                {
                    await Task.Delay(50, cancel);
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            return found; // time's up, or this network can't be asked
        }
    }

    private static Answer? ReadAnswer(byte[] data)
    {
        try
        {
            var answer = data.Length < 1024 ? JsonSerializer.Deserialize<Answer>(data) : null;
            return answer is { App: nameof(UtilitySuite), Fingerprint.Length: 64 } ? answer : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
