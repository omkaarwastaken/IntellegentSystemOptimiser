using System.Diagnostics;
using System.Text.Json.Serialization;
using UtilitySuite.BackgroundProcessIntelligence.Enumeration.Models;
using UtilitySuite.BackgroundProcessIntelligence.Reputation;
using UtilitySuite.Shared;
using UtilitySuite.Shared.CodeSigning;
using UtilitySuite.Shared.ProcessSafety;
using UtilitySuite.Shared.ProcessSafety.Models;

namespace UtilitySuite.Services;

public sealed class BackgroundApp : Choice
{
    // Most apps are really several programs working together. The user sees, and closes, one app. Empty for an app on
    // another PC, which keeps these to itself.
    [JsonIgnore]
    public IReadOnlyList<ProcessSample> Parts { get; init; } = [];

    public long MemoryBytes { get; init; }
}

public static class BackgroundAppsService
{
    private static readonly TimeSpan WatchFor = TimeSpan.FromSeconds(30);

    public static List<BackgroundApp> Scan()
    {
        var samples = BackgroundProcessSampler.SampleBackgroundProcesses(WatchFor, TimeSpan.FromSeconds(5));
        var validator = new ProcessSafetyValidator();
        var reputation = new HeuristicReputationScorer(new AuthenticodeSignatureVerifier());
        var runningCopies = CountRunningCopies();

        return samples
            .Where(sample => sample.ExecutablePath != null)
            .GroupBy(sample => sample.ExecutablePath!, StringComparer.OrdinalIgnoreCase)
            // Offer an app only if every part of it is idle and nothing else depends on it. If even one part is
            // busy, or wasn't something we were able to check, the whole app is left out.
            .Where(app => app.Count() == runningCopies.GetValueOrDefault(app.Key)
                && app.All(part => validator.Validate(part) is ProcessSafetyDecision.SafeToClose or ProcessSafetyDecision.WarnOpenHandles))
            .Select(app => ToBackgroundApp(app.Key, app.ToList(), reputation))
            .OrderByDescending(app => app.MemoryBytes)
            .ToList();
    }

    // Returns the apps that are still running afterwards.
    public static List<BackgroundApp> Close(IReadOnlyCollection<BackgroundApp> apps, bool force)
    {
        var executor = new ProcessCleanupExecutor(new ProcessSafetyValidator(), TimeSpan.FromSeconds(3));
        executor.Execute(apps.SelectMany(app => app.Parts), force);

        if (force) Thread.Sleep(500); // give Windows a moment to finish closing them

        return apps.Where(app => app.Parts.Any(IsStillRunning)).ToList();
    }

    private static BackgroundApp ToBackgroundApp(string path, List<ProcessSample> parts, HeuristicReputationScorer reputation)
    {
        var details = AppDetails.For(path, parts[0].ProcessName);
        var memory = parts.Sum(part => part.WorkingSetBytes);
        var score = reputation.Score(new ProcessInfo { Name = parts[0].ProcessName, ExecutablePath = path });

        return new BackgroundApp
        {
            Name = details.Name,
            Description = details.Maker == null ? "Maker unknown" : $"Made by {details.Maker}",
            Detail = $"{Words.Size(memory)} of memory",
            Warning = score.Tier == ReputationTier.HighSuspicion
                ? "We couldn't confirm who made this. If you don't recognise it, run a virus scan."
                : null,
            Parts = parts,
            MemoryBytes = memory
        };
    }

    private static Dictionary<string, int> CountRunningCopies()
    {
        var copies = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (ProcessQuery.GetPath(process.Id) is { } path) copies[path] = copies.GetValueOrDefault(path) + 1;
            }
        }

        return copies;
    }

    private static bool IsStillRunning(ProcessSample part)
    {
        try
        {
            using var process = Process.GetProcessById(part.Pid);
            return !process.HasExited && process.StartTime.ToUniversalTime() == part.StartedUtc;
        }
        catch
        {
            return false;
        }
    }
}
