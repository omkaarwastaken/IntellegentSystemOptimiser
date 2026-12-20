using System.Text.Json.Serialization;
using IntellegentSystemOptimiser.Debloat.Execution;
using IntellegentSystemOptimiser.Debloat.Models;
using IntellegentSystemOptimiser.Debloat.Validation;
using IntellegentSystemOptimiser.Enumerators;
using IntellegentSystemOptimiser.Safety;

namespace UtilitySuite.Services;

public sealed class ExtraApp : Choice
{
    // Null for an app on another PC, which keeps this to itself.
    [JsonIgnore]
    public AppxPackageInfo? Package { get; init; }
}

public static class ExtraAppsService
{
    private const string Retired = "Microsoft has retired this app, so you may not be able to get it back.";

    // Windows' internal names mean nothing to most people - "Microsoft.549981C3F5F10" is Cortana. An app that
    // isn't described here is never offered, because we couldn't tell the user what they'd be removing.
    private static readonly Dictionary<string, (string Name, string Description, string? Warning)> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.549981C3F5F10"] = ("Cortana", "Microsoft's old voice assistant", Retired),
        ["Microsoft.BingFinance"] = ("Money", "Stock market news", Retired),
        ["Microsoft.BingNews"] = ("News", "News headlines", null),
        ["Microsoft.BingWeather"] = ("Weather", "Weather forecasts", null),
        ["Clipchamp.Clipchamp"] = ("Clipchamp", "Video editor", "Keep this if you edit videos with it."),
        ["Microsoft.GamingApp"] = ("Xbox", "Find and play Xbox and Game Pass games", "Keep this if you play games from Xbox or Game Pass."),
        ["Microsoft.Getstarted"] = ("Tips", "Tips for using Windows", null),
        ["Microsoft.Microsoft3DViewer"] = ("3D Viewer", "Opens 3D models", Retired),
        ["Microsoft.MicrosoftOfficeHub"] = ("Microsoft 365", "Shortcut to Word, Excel and other Office apps", "Removing this doesn't remove Word or Excel."),
        ["Microsoft.MicrosoftSolitaireCollection"] = ("Solitaire Collection", "Card games", null),
        ["Microsoft.MixedReality.Portal"] = ("Mixed Reality Portal", "For virtual reality headsets", Retired),
        ["Microsoft.MSPaint"] = ("Paint 3D", "3D drawing. This is not the normal Paint app", Retired),
        ["Microsoft.People"] = ("People", "Address book", "Keep this if you store contacts in it."),
        ["Microsoft.PowerAutomateDesktop"] = ("Power Automate", "Automates repetitive office tasks", null),
        ["Microsoft.Print3D"] = ("Print 3D", "For 3D printers", Retired),
        ["Microsoft.SkypeApp"] = ("Skype", "Video calls. Skype itself closed down in 2025", Retired),
        ["Microsoft.Todos"] = ("Microsoft To Do", "To-do lists", "Keep this if you use it for your lists."),
        ["Microsoft.Wallet"] = ("Microsoft Pay", "Old payment app", Retired),
        ["Microsoft.WindowsFeedbackHub"] = ("Feedback Hub", "Sends feedback to Microsoft", null),
        ["Microsoft.XboxApp"] = ("Xbox Console Companion", "Old version of the Xbox app", Retired),
        ["Microsoft.YourPhone"] = ("Phone Link", "Shows your phone's messages and photos on your PC", "Keep this if you've linked your phone."),
        ["Microsoft.ZuneVideo"] = ("Films & TV", "Plays videos bought from Microsoft", "Keep this if you've bought films from Microsoft."),
        ["MicrosoftTeams"] = ("Microsoft Teams (free)", "Chat and video calls", "Keep this if you use Teams.")
    };

    public static List<ExtraApp> Scan()
    {
        var validator = new DebloatSafetyValidator();

        return AppxPackageEnumerator.ListInstalledPackages()
            .Where(package => package.PackageFullName.Length > 0
                && Known.ContainsKey(package.Name)
                && validator.Validate(package) == DebloatSafetyDecision.Approved)
            .Select(package =>
            {
                var (name, description, warning) = Known[package.Name];
                return new ExtraApp { Name = name, Description = description, Warning = warning, Package = package };
            })
            .OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // Returns the apps that couldn't be removed.
    public static List<ExtraApp> Remove(IReadOnlyCollection<ExtraApp> apps)
    {
        var report = new DebloatExecutor(new DebloatSafetyValidator(), new BackupService())
            .Execute(apps.Select(app => app.Package!));

        var removed = report.Items
            .Where(item => item.Disposition == DebloatDisposition.Removed)
            .Select(item => item.PackageFullName)
            .ToHashSet();

        return apps.Where(app => !removed.Contains(app.Package!.PackageFullName)).ToList();
    }
}
