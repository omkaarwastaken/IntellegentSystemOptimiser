namespace UtilitySuite.Services;

public enum Area
{
    CleanUp,
    StartUp,
    BackgroundApps,
    ExtraApps,
    Health
}

public enum CardState
{
    NotChecked,
    Checking,
    Good,
    LookAt,
    Optional,
    Unknown
}

public sealed record Finding(CardState State, string Status);

// Turns the results of a check into what the user is told about it. Used for this PC and any other, so they're
// always judged the same way.
public static class Findings
{
    private const long WorthCleaningBytes = 100L * 1024 * 1024;
    private const int ManyStartUpApps = 4;
    private const long WorthClosingBytes = 500L * 1024 * 1024;

    // Null if it hasn't been checked yet.
    public static Finding? For(Area area, PcCheck results) => area switch
    {
        Area.CleanUp => results.CleanUp is { } scan ? CleanUp(scan) : null,
        Area.StartUp => results.StartUp is { } scan ? StartUp(scan) : null,
        Area.BackgroundApps => results.BackgroundApps is { } apps ? Background(apps) : null,
        Area.ExtraApps => results.ExtraApps is { } apps ? ExtraApps(apps) : null,
        _ => results.Health is { } items ? Health(items) : null
    };

    private static Finding CleanUp(CleanUpScan scan)
    {
        if (scan.LeftoverBytes >= WorthCleaningBytes)
        {
            return new Finding(CardState.LookAt, $"{Words.Size(scan.LeftoverBytes)} of leftover files can be removed");
        }

        return scan.PersonalFiles.Count > 0
            ? new Finding(CardState.Optional, $"{Words.Count(scan.PersonalFiles.Count, "item")} in Downloads you may not need")
            : new Finding(CardState.Good, "Already tidy");
    }

    private static Finding StartUp(StartUpScan scan) => new(
        scan.OnCount >= ManyStartUpApps ? CardState.LookAt : CardState.Good,
        scan.OnCount == 0
            ? "No extra apps open when the PC is turned on"
            : $"{Words.Count(scan.OnCount, "app opens", "apps open")} when the PC is turned on");

    private static Finding Background(List<BackgroundApp> apps) => new(
        // A few quiet apps in the background are normal, so only suggest closing them when it would really help.
        apps.Count == 0 ? CardState.Good
            : apps.Sum(app => app.MemoryBytes) >= WorthClosingBytes ? CardState.LookAt
            : CardState.Optional,
        apps.Count > 0
            ? $"{Words.Count(apps.Count, "app is", "apps are")} running but not being used"
            : "No unused apps are running");

    private static Finding ExtraApps(List<ExtraApp> apps) => new(
        apps.Count > 0 ? CardState.Optional : CardState.Good,
        apps.Count > 0
            ? $"{Words.Count(apps.Count, "app")} that came with Windows, if you want to remove any"
            : "No unneeded extras found");

    private static Finding Health(List<HealthItem> items)
    {
        if (items.FirstOrDefault(item => item.Level == HealthLevel.LookAt) is { } problem)
        {
            return new Finding(CardState.LookAt, $"{problem.Title}: click to see more");
        }

        return items.Any(item => item.Level == HealthLevel.Unknown)
            ? new Finding(CardState.Unknown, "Some things couldn't be checked")
            : new Finding(CardState.Good, "No problems found");
    }
}
