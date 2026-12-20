using System.IO;
using System.Text.Json;

namespace UtilitySuite.Remote;

// A PC that this one looks after.
public sealed record SavedPc(string Name, string Address, int Port, string Fingerprint);

// A PC that may look after this one.
public sealed record AllowedPc(string Name, string Fingerprint);

// What this PC remembers about the others. The app and the helper are separate programs that share these files, so
// they're read afresh each time. Nothing is written until the user adds a PC or switches the helper on.
public sealed class RemoteStore(string folder)
{
    public const int DefaultPort = 47821;

    private readonly Lock _lock = new();
    private PcIdentity? _identity;

    public static RemoteStore ForThisUser { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IntelligentSystemOptimiser", "MyPcs"));

    public string Folder { get; } = folder;

    public PcIdentity Identity
    {
        get
        {
            lock (_lock)
            {
                Directory.CreateDirectory(Folder);
                return _identity ??= PcIdentity.LoadOrCreate(Path.Combine(Folder, "identity.json"));
            }
        }
    }

    public List<SavedPc> Pcs => Read<SavedPc>("pcs.json");

    public List<AllowedPc> Allowed => Read<AllowedPc>("allowed.json");

    public void Save(SavedPc pc) => Change<SavedPc>("pcs.json", all =>
    {
        var index = all.FindIndex(known => known.Fingerprint == pc.Fingerprint);
        if (index < 0) all.Add(pc);
        else all[index] = pc;
    });

    public void Remove(SavedPc pc) => Change<SavedPc>("pcs.json", all => all.RemoveAll(known => known.Fingerprint == pc.Fingerprint));

    public AllowedPc? FindAllowed(string fingerprint) => Allowed.FirstOrDefault(pc => pc.Fingerprint == fingerprint);

    public void Allow(AllowedPc pc) => Change<AllowedPc>("allowed.json", all =>
    {
        all.RemoveAll(known => known.Fingerprint == pc.Fingerprint);
        all.Add(pc);
    });

    public void Forbid(AllowedPc pc) => Change<AllowedPc>("allowed.json", all => all.RemoveAll(known => known.Fingerprint == pc.Fingerprint));

    public void ForbidAll() => Change<AllowedPc>("allowed.json", all => all.Clear());

    // A name from another PC, made safe to show: one short line of ordinary characters.
    public static string CleanName(string? name)
    {
        var cleaned = new string((name ?? "").Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray()).Trim();
        return cleaned.Length == 0 ? "Unnamed PC" : cleaned.Length > 40 ? cleaned[..40] : cleaned;
    }

    private List<T> Read<T>(string file)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(File.ReadAllText(Path.Combine(Folder, file))) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return []; // nothing saved yet, or damaged: the PCs need adding again
        }
    }

    private void Change<T>(string file, Action<List<T>> change)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(Folder);
            var all = Read<T>(file);
            change(all);

            // Replaced in one go, so a power cut can't leave half a file.
            var path = Path.Combine(Folder, file);
            File.WriteAllText(path + ".new", JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(path + ".new", path, overwrite: true);
        }
    }
}
