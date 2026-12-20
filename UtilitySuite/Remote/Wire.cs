using System.Buffers.Binary;
using System.IO;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace UtilitySuite.Remote;

public sealed record Message(int Id, string Kind, JsonElement? Data = null)
{
    public static Message With<T>(int id, string kind, T data) => new(id, kind, JsonSerializer.SerializeToElement(data));

    public T Read<T>() => (Data is { } data ? data.Deserialize<T>() : default)
        ?? throw new InvalidDataException($"The \"{Kind}\" message was empty.");
}

// What the PCs say to each other before any work starts.
public sealed record Hello(int Version, string Name, bool WantsToPair);

public sealed record Prove(byte[] Salt);

public sealed record Proof(byte[] Value);

public sealed record Welcome(string Name, byte[]? Proof = null);

public sealed record Refused(string Reason);

// The jobs one PC can ask another to do. This is the whole list: there's no way to send a command, a file name or a
// program. Anything that changes something names items from a list that the other PC made itself.
public static class Jobs
{
    public const string State = "state";
    public const string ScanCleanUp = "scan-clean-up";
    public const string CleanUp = "clean-up";
    public const string ScanStartUp = "scan-start-up";
    public const string SetStartUp = "set-start-up";
    public const string ScanBackgroundApps = "scan-background-apps";
    public const string CloseApps = "close-apps";
    public const string ScanExtraApps = "scan-extra-apps";
    public const string RemoveApps = "remove-apps";
    public const string CheckHealth = "check-health";
    public const string CheckDeviceUpdates = "check-device-updates";
    public const string Repair = "repair";
}

public sealed record StateReply(bool IsRepairing);

public sealed record CleanUpRequest(string Scan, bool Leftovers, string[] Files);

public sealed record SetStartUpRequest(string App, bool On);

public sealed record CloseAppsRequest(string[] Apps, bool Force);

public sealed record RemoveAppsRequest(string[] Apps);

// The kinds of answer to a job.
public static class Answers
{
    public const string Done = "done";
    public const string Progress = "progress";
    public const string Changed = "changed"; // the list it was about is out of date
    public const string Failed = "failed";
}

// Whole messages over a connection: four bytes for the length, then JSON.
public sealed class MessageStream(Stream stream) : IDisposable
{
    private readonly SemaphoreSlim _sending = new(1);

    public async Task SendAsync(Message message, CancellationToken cancel = default)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(message);
        var packet = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(packet, body.Length);
        body.CopyTo(packet, 4);

        await _sending.WaitAsync(cancel);
        try
        {
            await stream.WriteAsync(packet, cancel);
            await stream.FlushAsync(cancel);
        }
        finally
        {
            _sending.Release();
        }
    }

    // Null when the other side has closed the connection. Anything longer than maxBytes is refused unread.
    public async Task<Message?> ReceiveAsync(int maxBytes, CancellationToken cancel = default)
    {
        var header = new byte[4];
        if (await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancel) < header.Length) return null;

        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length <= 0 || length > maxBytes) throw new InvalidDataException("The message was too long.");

        var body = new byte[length];
        await stream.ReadExactlyAsync(body, cancel);

        try
        {
            return JsonSerializer.Deserialize<Message>(body) ?? throw new InvalidDataException("The message was empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The message made no sense.", ex);
        }
    }

    public void Dispose() => stream.Dispose();
}

// The encrypted connection. Both sides must show a certificate. Any certificate is let through here, and the caller must
// then check the fingerprint: a paired PC has a known one, and a PC that's being added has to prove it knows the code.
public static class SecureLink
{
    // Long lists of files are the largest thing sent. Anything bigger than this is a mistake or an attack.
    public const int LargestAnswer = 64 * 1024 * 1024;
    public const int LargestRequest = 4 * 1024 * 1024;
    public const int LargestGreeting = 4 * 1024;

    public const int Version = 1;

    public static async Task<(SslStream Stream, string Fingerprint)> AsMainAsync(Stream network, PcIdentity me, CancellationToken cancel)
    {
        var secure = new SslStream(network);
        try
        {
            await secure.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "utility-suite",
                ClientCertificateContext = SslStreamCertificateContext.Create(me.Certificate, null, offline: true),
                RemoteCertificateValidationCallback = AcceptAnyCertificate,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck
            }, cancel);
            return (secure, Check(secure));
        }
        catch
        {
            await secure.DisposeAsync();
            throw;
        }
    }

    public static async Task<(SslStream Stream, string Fingerprint)> AsHelperAsync(Stream network, PcIdentity me, CancellationToken cancel)
    {
        var secure = new SslStream(network);
        try
        {
            await secure.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificateContext = SslStreamCertificateContext.Create(me.Certificate, null, offline: true),
                ClientCertificateRequired = true,
                RemoteCertificateValidationCallback = AcceptAnyCertificate,
                CertificateRevocationCheckMode = X509RevocationMode.NoCheck
            }, cancel);
            return (secure, Check(secure));
        }
        catch
        {
            await secure.DisposeAsync();
            throw;
        }
    }

    private static bool AcceptAnyCertificate(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors) => certificate != null;

    private static string Check(SslStream secure)
    {
        if (secure.SslProtocol < SslProtocols.Tls12) throw new AuthenticationException("The connection isn't secure enough.");
        return PcIdentity.FingerprintOf(secure.RemoteCertificate ?? throw new AuthenticationException("The other PC didn't say who it is."));
    }
}
