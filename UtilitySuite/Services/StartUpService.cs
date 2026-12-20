using System.ComponentModel;
using System.Text.Json.Serialization;
using IntellegentSystemOptimiser.Enumerators;
using IntellegentSystemOptimiser.Safety;
using IntellegentSystemOptimiser.Startup.Execution;
using IntellegentSystemOptimiser.Startup.Models;
using IntellegentSystemOptimiser.Startup.Validation;

namespace UtilitySuite.Services;

public sealed class StartUpApp : INotifyPropertyChanged
{
    private bool _isOn;

    public required string Name { get; init; }
    public required string Description { get; init; }

    // Null for an app on another PC, which keeps this to itself.
    [JsonIgnore]
    public StartupCandidate? Entry { get; init; }

    // See Choice.Key.
    public string Key { get; set; } = string.Empty;

    public bool IsOn
    {
        get => _isOn;
        set
        {
            _isOn = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsOn)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed record StartUpScan(IReadOnlyList<StartUpApp> Apps, int ProtectedCount)
{
    public int OnCount => Apps.Count(app => app.IsOn);
}

public static class StartUpService
{
    public const string AdministratorCommand = "--set-startup";

    private const string EveryoneOnThisPc = "HKLM";

    // asksPermission: whether Windows will ask the user before changing an app that's shared by everyone on the PC.
    public static StartUpScan Scan(bool asksPermission = true)
    {
        var validator = new StartupSafetyValidator();
        var all = StartupEnumerator.ListStartupCandidates();
        var allowed = all.Where(entry => validator.Validate(entry) == StartupSafetyDecision.Approved).ToList();

        var apps = allowed
            .Select(entry =>
            {
                var details = AppDetails.For(entry.ProgramPath, entry.DisplayName);
                var maker = details.Maker == null ? "Maker unknown" : $"Made by {details.Maker}";
                return new StartUpApp
                {
                    Name = details.Name,
                    Description = asksPermission && NeedsPermission(entry) ? $"{maker} · Windows will ask for permission" : maker,
                    Entry = entry,
                    IsOn = entry.IsEnabled
                };
            })
            .OrderByDescending(app => app.IsOn)
            .ThenBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new StartUpScan(apps, all.Count - allowed.Count);
    }

    public static Task<PermissionResult> SetAsync(StartUpApp app, bool on)
    {
        if (!NeedsPermission(app.Entry!) || Elevation.IsAdministrator)
        {
            return Task.Run(() => Apply(app.Entry!, on) ? PermissionResult.Done : PermissionResult.Failed);
        }

        return Elevation.RunAsync(AdministratorArguments(app, on));
    }

    public static string[] AdministratorArguments(StartUpApp app, bool on) =>
        [AdministratorCommand, on ? "on" : "off", app.Entry!.Source.ToString(), app.Entry.RegistryKeyPath ?? "", app.Entry.Identifier];

    // Runs with administrator rights, in a second copy of the app or in the helper's task (see AdministratorJobs). It doesn't trust what it was told: it looks the entry
    // up again for itself and applies the same safety rules, so it can only ever switch an ordinary start-up
    // app on or off.
    public static bool ApplyAsAdministrator(string[] arguments)
    {
        if (arguments is not [AdministratorCommand, "on" or "off", var source, var keyPath, var identifier]) return false;

        var entry = StartupEnumerator.ListStartupCandidates().FirstOrDefault(candidate =>
            candidate.RegistryHive == EveryoneOnThisPc
            && candidate.Source.ToString() == source
            && (candidate.RegistryKeyPath ?? "") == keyPath
            && candidate.Identifier == identifier);

        return entry != null && Apply(entry, arguments[1] == "on");
    }

    private static bool Apply(StartupCandidate entry, bool on)
    {
        if (new StartupSafetyValidator().Validate(entry) != StartupSafetyDecision.Approved) return false;

        try
        {
            new BackupService().Record("Startup", $"{entry.Source}_{entry.Identifier}", entry);
            StartupSwitch.Set(entry, on);
            return StartupSwitch.IsOn(entry) == on;
        }
        catch
        {
            return false;
        }
    }

    public static bool NeedsPermission(StartupCandidate entry) => entry.RegistryHive == EveryoneOnThisPc;
}
