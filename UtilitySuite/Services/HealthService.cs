using System.IO;
using UtilitySuite.CrashAnalyzer.Reliability;
using UtilitySuite.CrashAnalyzer.Reporting;
using UtilitySuite.DriverHealthMonitor.DiskHealth;
using UtilitySuite.DriverHealthMonitor.UpdateCheck;

namespace UtilitySuite.Services;

public enum HealthLevel
{
    Good,
    LookAt,
    Unknown
}

public sealed record HealthItem(string Title, HealthLevel Level, string Message);

public sealed record DeviceUpdates(HealthItem Result, bool HasUpdates);

public static class HealthService
{
    private const int Days = 30;
    private const double LowSpaceShare = 0.10;

    public static List<HealthItem> Check()
    {
        var drives = Task.Run(CheckDrives);
        var problems = Task.Run(() => CheckRecentProblems().ToList());
        return new[] { CheckSpace(), drives.Result }.Concat(problems.Result).ToList();
    }

    private static HealthItem CheckSpace()
    {
        const string Title = "Storage space";

        var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        var summary = $"{Words.Size(drive.AvailableFreeSpace)} free out of {Words.Size(drive.TotalSize)}.";

        return drive.AvailableFreeSpace < drive.TotalSize * LowSpaceShare
            ? new HealthItem(Title, HealthLevel.LookAt, $"{summary} Windows can slow down when space is this low. Try \"Free up space\".")
            : new HealthItem(Title, HealthLevel.Good, $"{summary} That's enough for Windows to run well.");
    }

    private static HealthItem CheckDrives()
    {
        const string Title = "Hard drive";

        var drives = new PhysicalDiskHealthReader().CheckAll();
        if (drives.Count == 0) return new HealthItem(Title, HealthLevel.Unknown, "Windows didn't tell us how your drive is doing.");

        var failing = drives.Where(drive => drive.PredictFailure).Select(drive => drive.InstanceName).ToList();
        return failing.Count > 0
            ? new HealthItem(Title, HealthLevel.LookAt,
                $"Windows has found a problem with {Words.List(failing)}. Copy your important files somewhere safe soon, then ask a repair shop to look at it.")
            : new HealthItem(Title, HealthLevel.Good, "Windows reports no problems.");
    }

    private static IEnumerable<HealthItem> CheckRecentProblems()
    {
        const string WindowsTitle = "Windows crashes";
        const string AppsTitle = "App crashes";

        var problems = new RecentProblemsReader().Read(Days);
        if (problems == null)
        {
            yield return new HealthItem(WindowsTitle, HealthLevel.Unknown, "We couldn't read Windows' crash history.");
            yield break;
        }

        if (problems.BlueScreenCodes.Count > 0)
        {
            var advice = problems.BlueScreenCodes[0] is { } code
                ? BugCheckCatalog.Describe(code).PlainAdvice
                : BugCheckCatalog.DeviceAdvice;

            yield return new HealthItem(WindowsTitle, HealthLevel.LookAt,
                $"Windows crashed with a blue screen {Times(problems.BlueScreenCodes.Count)} in the last {Days} days. {advice}");
        }
        else if (problems.SuddenShutdowns > 0)
        {
            yield return new HealthItem(WindowsTitle, HealthLevel.LookAt,
                $"Your PC switched off without shutting down properly {Times(problems.SuddenShutdowns)} in the last {Days} days. " +
                "That happens if the power is cut, the battery runs out, or the power button is held down.");
        }
        else
        {
            yield return new HealthItem(WindowsTitle, HealthLevel.Good, $"None in the last {Days} days.");
        }

        // Every app crashes now and then. Only mention one that keeps doing it.
        var repeated = problems.AppCrashes.Where(crash => crash.Count >= 3).ToList();
        yield return repeated.Count > 0
            ? new HealthItem(AppsTitle, HealthLevel.LookAt,
                $"{Words.List(repeated.Select(crash => $"{FriendlyName(crash.AppName)} ({Times(crash.Count)})").ToList())} stopped working in the last {Days} days. Updating or reinstalling usually helps.")
            : new HealthItem(AppsTitle, HealthLevel.Good, $"No app has been crashing repeatedly in the last {Days} days.");
    }

    // Can take several minutes, so it only runs when the user asks for it.
    public static DeviceUpdates CheckDeviceUpdates()
    {
        const string Title = "Device updates";

        var search = new WindowsUpdateDriverChecker().SearchAvailableDriverUpdates();
        if (!search.Success)
        {
            return new DeviceUpdates(new HealthItem(Title, HealthLevel.Unknown, "We couldn't reach Windows Update. Check your internet connection and try again."), false);
        }

        if (search.Updates.Count == 0)
        {
            return new DeviceUpdates(new HealthItem(Title, HealthLevel.Good, "Windows Update has no device updates waiting for you."), false);
        }

        var names = search.Updates.Select(update => update.Title).Distinct().ToList();
        return new DeviceUpdates(new HealthItem(Title, HealthLevel.LookAt,
            $"{Words.Count(names.Count, "update is", "updates are")} ready: {Words.List(names)}. You can install {(names.Count == 1 ? "it" : "them")} from Windows Update."), true);
    }

    private static string Times(int count) => count switch { 1 => "once", 2 => "twice", _ => $"{count} times" };

    private static string FriendlyName(string fileName) =>
        fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? fileName[..^4] : fileName;
}
