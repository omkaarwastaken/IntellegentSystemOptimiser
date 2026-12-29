using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UtilitySuite.Services;

namespace UtilitySuite.Remote;

// Names the Windows PCs on the same network, whether or not Utility Suite is on them. That way "Add a PC" can say which ones
// still need setting up, instead of finding nothing. It only asks what Windows tells every PC on the network anyway, and it
// can't do anything with them. A PC that keeps itself hidden isn't found.
public static class NearbyPcs
{
    // Windows PCs share updates with each other, and say so under this name (mDNS, as used by printers and phones).
    private static readonly byte[] UpdateSharing = [6, .. "_dosvc"u8, 4, .. "_tcp"u8, 5, .. "local"u8, 0];
    private static readonly byte[] WhoSharesUpdates = [0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, .. UpdateSharing, 0, 12, 0x80, 1];

    // With update sharing off, a PC may still answer to its workgroup (NetBIOS). "WORKGROUP" is what Windows calls it unless
    // someone changes it. The letters are that name, and "*", in the form NetBIOS uses.
    private static readonly byte[] WhoIsInWorkgroup = [0x12, 0x34, 1, 0x10, 0, 1, 0, 0, 0, 0, 0, 0, 32, .. "FHEPFCELEHFCEPFFFACACACACACACAAA"u8, 0, 0, GroupReply, 0, 1];
    private static readonly byte[] WhatAreYouCalled = [0x12, 0x34, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 32, .. "CKAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"u8, 0, 0, NamesReply, 0, 1];

    private const byte GroupReply = 0x20;
    private const byte NamesReply = 0x21;

    // The ports are Windows' own. Only the checks use others.
    public static async Task<List<string>> FindAsync(TimeSpan wait, int updatePort = 5353, int namePort = 137, CancellationToken cancel = default)
    {
        var names = await Discovery.AskEverywhereAsync(
            [(WhoSharesUpdates, new IPEndPoint(IPAddress.Parse("224.0.0.251"), updatePort)), (WhoIsInWorkgroup, new IPEndPoint(IPAddress.Broadcast, namePort))],
            Read, wait, cancel);
        return names.Distinct().ToList();

        string? Read(UdpClient socket, UdpReceiveResult received)
        {
            var reply = received.Buffer;
            if (received.RemoteEndPoint.Port == updatePort) return NameOfSharer(reply);
            if (received.RemoteEndPoint.Port != namePort || reply.Length < 57) return null;

            // The first answer only says that some PC is in the workgroup, so ask that one for its name.
            if (reply[47] == GroupReply) socket.Send(WhatAreYouCalled, received.RemoteEndPoint);
            return reply[47] == NamesReply ? NameInList(reply) : null;
        }
    }

    // Leaves out this PC and those that are ready to be added.
    public static List<string> NotSetUp(IEnumerable<string> nearby, IEnumerable<FoundPc> ready)
    {
        var known = ready.Select(pc => pc.Name).Append(Environment.MachineName).Select(Short).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return nearby.Where(name => !known.Contains(Short(name))).DistinctBy(Short, StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList();

        // Windows gives a long name in full in one place, and cut off after 15 characters in another.
        static string Short(string name) => name.Length > 15 ? name[..15] : name;
    }

    // What to do next, shown above the box for typing a name or address.
    public static string Advice(int ready, IReadOnlyCollection<string> notSetUp)
    {
        if (notSetUp.Count > 0)
        {
            var (what, where) = notSetUp.Count == 1
                ? ("is on your network, but isn't set up yet", "On that PC")
                : ("are on your network, but aren't set up yet", "On the one you want to add");
            return $"{Words.List(notSetUp)} {what}. {where}, open the newest Utility Suite, choose My PCs, and switch on \"Let another PC look after this one\". "
                + "Then click Look again here. Or type a name or address:";
        }

        return ready > 0
            ? "Not in the list? Type its name or address instead:"
            : "None found yet. Check that it's switched on there and on the same network, then look again. Or type its name or address:";
    }

    // Goes through the parts of the answer, up to the one that says which PC the updates come from.
    private static string? NameOfSharer(byte[] reply)
    {
        const int WhichPc = 33;

        if (reply.AsSpan().IndexOf(UpdateSharing) < 0) return null; // about something else

        try
        {
            var at = 12;
            for (var questions = Number(4); questions > 0; questions--) at = AfterName(at) + 4;
            for (var parts = Number(6) + Number(8) + Number(10); parts > 0; parts--)
            {
                at = AfterName(at);
                var content = at + 10;
                if (Number(at) == WhichPc) return PcName(Encoding.UTF8.GetString(reply, content + 7, reply[content + 6]));
                at = content + Number(at + 8);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException)
        {
            // Cut short, or it makes no sense.
        }

        return null;

        int Number(int position) => BinaryPrimitives.ReadUInt16BigEndian(reply.AsSpan(position));

        // A name is a row of words, each with its length in front. It ends with an empty word, or refers to an earlier name.
        int AfterName(int position)
        {
            while (reply[position] is > 0 and < 0xC0) position += reply[position] + 1;
            return position + (reply[position] == 0 ? 1 : 2);
        }
    }

    // A PC goes by several names: its own, its workgroup's, and one for each thing it shares.
    private static string? NameInList(byte[] reply)
    {
        const int IsGroup = 0x80;

        for (int at = 57, left = reply[56]; left > 0 && at + 18 <= reply.Length; at += 18, left--)
        {
            if (reply[at + 15] == 0 && (reply[at + 16] & IsGroup) == 0) return PcName(Encoding.Latin1.GetString(reply, at, 15).TrimEnd());
        }

        return null;
    }

    // Anything on the network can answer, so only what Windows allows as a PC's name is ever shown.
    private static string? PcName(string name) =>
        name.Length is > 0 and <= 63 && name.All(c => char.IsLetterOrDigit(c) || c is '-' or '_') ? name : null;
}
