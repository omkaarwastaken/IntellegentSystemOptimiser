using System.Collections.Generic;
using UtilitySuite.DriverHealthMonitor.Inventory.Models;

namespace UtilitySuite.DriverHealthMonitor.UpdateCheck.Models
{
    public class DriverUpdateMatch
    {
        public DriverInfo InstalledDriver { get; set; } = new();
        public DriverUpdateCandidate AvailableUpdate { get; set; } = new();
    }

    public class DriverUpdateReport
    {
        // Microsoft/Windows-authored and generic "(Standard ...)" class drivers - no third-party vendor to
        // check an update against, and not what this feature is for.
        public int SkippedMicrosoftOrGenericCount { get; set; }

        // Non-Microsoft drivers actually checked against Windows Update.
        public int CheckedCount { get; set; }

        // Checked, and Windows Update reports nothing newer.
        public int UpToDateCount { get; set; }

        public List<DriverUpdateMatch> UpdatesAvailable { get; set; } = new();
    }
}
