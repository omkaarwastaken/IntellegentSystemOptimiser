using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace UtilitySuite.Remote;

// How PCs recognise each other: a certificate each one makes for itself the first time it's needed. Windows keeps the
// private half for this user, and doesn't let anyone copy it, so it can't be taken to another PC.
public sealed class PcIdentity
{
    // What's saved: the public half, and the name Windows knows the private half by.
    private sealed record Saved(string KeyName, byte[] Certificate);

    private readonly string _path;
    private readonly string _keyName;

    private PcIdentity(string path, Saved saved)
    {
        _path = path;
        _keyName = saved.KeyName;

        using var key = new ECDsaCng(CngKey.Open(saved.KeyName));
        using var certificate = X509CertificateLoader.LoadCertificate(saved.Certificate);
        Certificate = certificate.CopyWithPrivateKey(key);
        Fingerprint = FingerprintOf(Certificate);
    }

    public X509Certificate2 Certificate { get; }

    public string Fingerprint { get; }

    public static string FingerprintOf(X509Certificate certificate) => Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()));

    public static PcIdentity LoadOrCreate(string path)
    {
        // The app and its helper may both be the first to need it.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                if (File.Exists(path)) return new PcIdentity(path, JsonSerializer.Deserialize<Saved>(File.ReadAllText(path))!);

                var made = Make();
                try
                {
                    using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    JsonSerializer.Serialize(file, made);
                }
                catch (IOException)
                {
                    DeleteKey(made.KeyName); // the other one was first, so use theirs
                    throw;
                }

                return new PcIdentity(path, made);
            }
            catch (IOException) when (attempt < 20)
            {
                Thread.Sleep(50);
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException or NullReferenceException && attempt < 20)
            {
                // Damaged, or copied from another PC or Windows account. Start afresh; the PCs need adding again.
                File.Delete(path);
            }
        }
    }

    // Removes it from this PC for good.
    public void Delete()
    {
        Certificate.Dispose();
        DeleteKey(_keyName);
        File.Delete(_path);
    }

    private static Saved Make()
    {
        var name = $"Utility Suite {Guid.NewGuid():N}";
        using var key = new ECDsaCng(CngKey.Create(CngAlgorithm.ECDsaP256, name, new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.None }));

        var request = new CertificateRequest("CN=Utility Suite", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            [new Oid("1.3.6.1.5.5.7.3.1"), new Oid("1.3.6.1.5.5.7.3.2")], critical: false)); // both ends of a connection

        // The dates don't matter, because each PC only trusts the exact certificates it was paired with. They're wide
        // so that a PC with the wrong date still works.
        using var certificate = request.CreateSelfSigned(new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2200, 1, 1, 0, 0, 0, TimeSpan.Zero));
        return new Saved(name, certificate.RawData);
    }

    private static void DeleteKey(string name)
    {
        if (CngKey.Exists(name)) CngKey.Open(name).Delete();
    }
}
