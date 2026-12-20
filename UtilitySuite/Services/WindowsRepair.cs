using IntellegentSystemOptimiser.Repair;
using IntellegentSystemOptimiser.Safety;

namespace UtilitySuite.Services;

// Windows' own repair tools (DISM, then SFC), after saving a restore point. Needs administrator rights.
public static class WindowsRepair
{
    // Returns whether Windows could fix everything.
    public static async Task<bool> RunAsync(IProgress<string> step)
    {
        step.Report("Step 1 of 4: Saving a restore point, in case you want to go back");
        await Task.Run(() => new RestorePointService().TryCreateRestorePoint("Utility Suite - before repairing Windows"));

        var report = await Task.Run(() => new WindowsRepairWorkflowService(new CbsLogParser()).RunAsync(progress: new PhaseNames(step)));

        return report.IsSuccessful && !report.AllFindings.Any(finding => finding.Category == RepairFindingCategory.StillBroken);
    }

    private sealed class PhaseNames(IProgress<string> step) : IProgress<RepairPhase>
    {
        public void Report(RepairPhase phase) => step.Report(phase switch
        {
            RepairPhase.ScanHealth => "Step 2 of 4: Looking for damaged Windows files",
            RepairPhase.RestoreHealth => "Step 3 of 4: Getting fresh copies from Microsoft if any are needed",
            _ => "Step 4 of 4: Checking everything one last time"
        });
    }
}
