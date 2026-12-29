using System.Net;
using System.Net.Sockets;
using System.Text;
using UtilitySuite.Remote;

// "Add a PC" also names the Windows PCs on the network that aren't set up yet. The replies below came from a real Windows 11
// PC, with its name and addresses replaced.
public sealed class NearbyChecks(Action<string, bool> check)
{
    private const string Name = "DENS-OFFICE-PC1";

    // Windows' update sharing says which PC offers it.
    private static readonly byte[] SharesUpdates = Convert.FromHexString(
        "000084000000000100000004065F646F737663045F746370056C6F63616C00000C00010000119400230F44454E532D4F46464943452D504331065F646F737663045F" +
        "746370056C6F63616C000F44454E532D4F46464943452D504331065F646F737663045F746370056C6F63616C00002100010000007800" +
        "1D000000001E000F44454E532D4F46464943452D504331056C6F63616C00C04C0010000100001194001E07503D363532383015534830303D41414141414141414141" +
        "4141414141410F44454E532D4F46464943452D504331056C6F63616C0000010001000000" +
        "3C0004C000020AC0C0001C00010000003C0010FE800000000000000000000000000001");

    // Windows' network names: first "I'm in that workgroup", then, when asked, the names the PC goes by.
    private static readonly byte[] InWorkgroup = Convert.FromHexString(
        "12348500000000010000000020464845504643454C4548464345504646464143414341434143414341434141410000200001000493E0000C8000C000020A8000C000020B");

    private static readonly byte[] ItsNames = Convert.FromHexString(
        "12348400000000010000000020434B4141414141414141414141414141414141414141414141414141414141410000210001000000000065" +
        "0344454E532D4F46464943452D504331000400574F524B47524F555020202020202000840044454E532D4F46464943452D504331200400" +
        "02000000000100000000000000000000000000000000000000000000000000000000000000000000000000000000");

    public async Task RunAsync()
    {
        await Task.WhenAll(FindsPcsAsync(), IgnoresNonsenseAsync());
        LeavesOutPcsThatAreReady();
        SaysWhatToDo();
    }

    private async Task FindsPcsAsync()
    {
        using var updates = new Answerer(_ => [SharesUpdates]);
        using var names = new Answerer(AnswerNames);
        using var silent = new Answerer(_ => []);

        var both = await Task.WhenAll(LookAsync(updates.Port, silent.Port), LookAsync(silent.Port, names.Port), LookAsync(silent.Port, silent.Port));
        check("a PC that shares Windows updates is noticed", both[0].SequenceEqual([Name]));
        check("a PC that only gives its network name is noticed", both[1].SequenceEqual([Name]));
        check("when nobody answers, no PC is made up", both[2].Count == 0);
    }

    // Anything on the network can answer, so an answer may be cut short, meaningless or meant to cause trouble.
    private async Task IgnoresNonsenseAsync()
    {
        var pointsAtItself = SharesUpdates.ToArray();
        pointsAtItself[12] = 0xC0;
        pointsAtItself[13] = 12;
        var tooManyNames = ItsNames.ToArray();
        tooManyNames[56] = 255;
        tooManyNames[72] = 0x20; // so the right name isn't the first one
        tooManyNames[108] = 0x80;

        using var updates = new Answerer(_ =>
        [
            [], [0], new byte[12], Enumerable.Repeat((byte)0xFF, 500).ToArray(), Enumerable.Repeat((byte)0xC0, 500).ToArray(), pointsAtItself,
            Replace(SharesUpdates, "_dosvc", "_print"), // something else that a printer might offer
            .. Enumerable.Range(1, 15).Select(part => SharesUpdates[..(part * 9)]),
            Replace(SharesUpdates, Name, "KIDS\r\nPC\t\u0007\u0001\u0002\u0003\u0004\u0005"),
            Replace(SharesUpdates, Name, "Call us now! :)"), // a PC's name can't have spaces, so this isn't one
            Replace(SharesUpdates, Name, "KIDS-LAPTOP-PC2")
        ]);
        using var names = new Answerer(question => AsksForNames(question)
            ? [[], new byte[57], tooManyNames, .. Enumerable.Range(1, 8).Select(part => ItsNames[..(part * 9)]), ItsNames]
            : [InWorkgroup[..20], InWorkgroup]);

        var found = await LookAsync(updates.Port, names.Port);
        check($"nonsense is skipped, and real answers after it still count ({string.Join(" | ", found.Select(Uri.EscapeDataString))})",
            found.Order().SequenceEqual([Name, "KIDS-LAPTOP-PC2"]));
    }

    private void LeavesOutPcsThatAreReady()
    {
        FoundPc[] ready = [new("KITCHEN", "x", "192.0.2.1"), new("GRANDMOTHERS-LA", "y", "192.0.2.2")];
        var me = Environment.MachineName;

        var left = NearbyPcs.NotSetUp(["kitchen", Name, me, me.ToLowerInvariant(), "Grandmothers-Laptop", Name.ToLowerInvariant(), "ATTIC"], ready);
        check("only PCs that aren't set up are listed as such, once each", left.SequenceEqual(["ATTIC", Name]));
    }

    private void SaysWhatToDo()
    {
        const string steps = "switch on \"Let another PC look after this one\"";

        var one = NearbyPcs.Advice(ready: 0, [Name]);
        check("a PC that isn't set up is named, with what to do on it", one.StartsWith($"{Name} is on your network, but isn't set up yet.") && one.Contains(steps));
        check("several are named together", NearbyPcs.Advice(ready: 1, ["ATTIC", Name]).StartsWith($"ATTIC and {Name} are on your network, but aren't set up yet."));
        check("with nothing found, it says so", NearbyPcs.Advice(ready: 0, []).StartsWith("None found yet."));
        check("a screen reader says just the PC's name", new UtilitySuite.PcChoice("KITCHEN", new FoundPc("KITCHEN", "x", "192.0.2.1")).ToString() == "KITCHEN");
        check("with only ready PCs, there's nothing to set up", !NearbyPcs.Advice(ready: 2, []).Contains(steps));
    }

    private static Task<List<string>> LookAsync(int updatePort, int namePort) => NearbyPcs.FindAsync(TimeSpan.FromSeconds(2.5), updatePort, namePort);

    private static byte[][] AnswerNames(byte[] question) => AsksForNames(question) ? [ItsNames] : [InWorkgroup];

    // The kind of question is in the byte after the name that's asked about.
    private static bool AsksForNames(byte[] question) => question.Length == 50 && question[47] == 0x21;

    private static byte[] Replace(byte[] message, string old, string with)
    {
        if (old.Length != with.Length) throw new ArgumentException("It has to stay the same length.");
        return Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(message).Replace(old, with));
    }

    // Stands in for the Windows PCs on the network.
    private sealed class Answerer : IDisposable
    {
        private readonly UdpClient _socket = new(new IPEndPoint(IPAddress.Loopback, 0));

        public Answerer(Func<byte[], byte[][]> answer) => _ = Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    var question = await _socket.ReceiveAsync();
                    foreach (var reply in answer(question.Buffer)) await _socket.SendAsync(reply, question.RemoteEndPoint);
                }
                catch (SocketException)
                {
                    // Whoever asked has gone.
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        });

        public int Port => ((IPEndPoint)_socket.Client.LocalEndPoint!).Port;

        public void Dispose() => _socket.Dispose();
    }
}
