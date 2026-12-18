using UtilitySuite.DriverHealthMonitor.Inventory.Models;
using UtilitySuite.Shared.Common;
using UtilitySuite.Shared.Safety;

namespace UtilitySuite.DriverHealthMonitor.UpdateSafety
{
    // This component deliberately never installs or downloads a driver automatically - see the research doc's
    // Cross-Component Safety Framework ("recommend, never auto-act"). What it DOES own is making sure a
    // rollback path exists before the *user* applies a change through Device Manager / Windows Update / a
    // vendor installer: export the current driver package and record a backup entry, then best-effort a
    // System Restore point.
    public class DriverBackupService
    {
        private readonly IBackupService _backupService;
        private readonly IRestorePointService _restorePointService;

        public DriverBackupService(IBackupService backupService, IRestorePointService restorePointService)
        {
            _backupService = backupService;
            _restorePointService = restorePointService;
        }

        // Returns the path pnputil exported the driver package to, or null if export failed.
        public string? PrepareForChange(DriverInfo driver, string exportRoot)
        {
            _restorePointService.TryCreateRestorePoint($"Driver Health Monitor - before updating {driver.DeviceName}");

            var (exitCode, _, stdErr) = ProcessRunner.Run(
                "pnputil.exe",
                new[] { "/export-driver", driver.InfName, exportRoot },
                timeoutMs: 30000);

            _backupService.Record("DriverHealthMonitor", driver.InfName, new
            {
                driver.DeviceName,
                driver.InfName,
                driver.DriverVersion,
                driver.DriverDate,
                ExportRoot = exportRoot,
                ExportExitCode = exitCode,
                ExportError = stdErr
            });

            return exitCode == 0 ? exportRoot : null;
        }
    }
}
