using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UtilitySuite.CrashAnalyzer.Ingestion.Models;
using UtilitySuite.DriverHealthMonitor.Inventory.Models;

namespace UtilitySuite.DriverHealthMonitor.BugCheckReference
{
    public class DriverCrashMatch
    {
        public string? BugCheckDescription { get; set; }
        public DriverInfo? MatchedDriver { get; set; }
    }

    // Cross-references a crash dump's faulting module (e.g. "VBoxMouse.sys") against this machine's
    // installed-driver inventory, so a driver-attributed crash shows manufacturer/version/signed status
    // instead of just a bare file name. Matches by binary file name only - DriverName is a full path
    // (e.g. C:\Windows\System32\drivers\VBoxMouse.sys) while a faulting module from cdb is typically
    // just the file name.
    public static class DriverCrashCorrelator
    {
        public static DriverCrashMatch Correlate(MinidumpSummary dump, List<DriverInfo> installedDrivers)
        {
            var match = new DriverCrashMatch();

            if (dump.BugCheckCode.HasValue)
            {
                match.BugCheckDescription = DriverRelatedBugChecks.Describe(dump.BugCheckCode.Value);
            }

            if (!string.IsNullOrEmpty(dump.FaultingModule))
            {
                var faultingFile = Path.GetFileName(dump.FaultingModule);
                match.MatchedDriver = installedDrivers.FirstOrDefault(d =>
                    !string.IsNullOrEmpty(d.DriverName) &&
                    string.Equals(Path.GetFileName(d.DriverName), faultingFile, StringComparison.OrdinalIgnoreCase));
            }

            return match;
        }
    }
}
