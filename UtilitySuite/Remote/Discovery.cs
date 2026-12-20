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
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(wait);

        // A PC can be on several networks at once, for example Wi-Fi and a cable. Ask on each of them.
        var answers = await Task.WhenAll(LocalAddresses().Select(address => AskAsync(address, port, limit.Token)));
        cancel.ThrowIfCancellationRequested();
        return answers.SelectMany(found => found).DistinctBy(pc => pc.Fingerprint).OrderBy(pc => pc.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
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

    private static async Task<List<FoundPc>> AskAsync(IPAddress from, int port, CancellationToken cancel)
    {
        var found = new List<FoundPc>();
        try
        {
            using var socket = new UdpClient(new IPEndPoint(from, 0)) { EnableBroadcast = true };
            var everyone = new IPEndPoint(IPAddress.IsLoopback(from) ? from : IPAddress.Broadcast, port);

            // Wi-Fi often loses a message like this, so ask a few times.
            var asking = Task.Run(async () =>
            {
                for (var i = 0; i < 3; i++)
                {
                    await socket.SendAsync(Encoding.ASCII.GetBytes(Question), everyone, cancel);
                    await Task.Delay(400, cancel);
                }
            }, cancel);

            while (true)
            {
                try
                {
                    var received = await socket.ReceiveAsync(cancel);
                    if (Read(received.Buffer) is { } answer) found.Add(new FoundPc(RemoteStore.CleanName(answer.Name), answer.Fingerprint, received.RemoteEndPoint.Address.ToString()));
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

    private static Answer? Read(byte[] data)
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
