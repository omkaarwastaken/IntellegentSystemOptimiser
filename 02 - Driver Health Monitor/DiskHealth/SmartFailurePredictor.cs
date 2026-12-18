using System;
using System.Collections.Generic;
using System.Linq;
using UtilitySuite.DriverHealthMonitor.DiskHealth.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.DriverHealthMonitor.DiskHealth
{
    // Read-only SMART failure-prediction check via WMI's root\wmi namespace. MSStorageDriver_FailurePredictStatus
    // only exposes a coarse "will this drive fail soon" boolean - it does NOT reliably decode individual SMART
    // attributes (Reallocated Sector Count, Pending Sector Count, etc.), and support varies by controller/driver
    // (notably many NVMe stacks don't populate it at all - treat an empty result as "unsupported here", not
    // "healthy").
    //
    // For the attribute-level detail called out in the research (raw Reallocated/Pending/Uncorrectable counts),
    // shell out to the open-source `smartctl` (smartmontools) instead of decoding the WMI raw bytes by hand -
    // it already understands per-vendor attribute layouts.
    // TODO: add an ISmartctlDiskReader that shells out to `smartctl.exe -a <drive> -j` and parses the JSON
    // output for the specific attributes named in the research doc.
    public class SmartFailurePredictor : IDiskFailurePredictor
    {
        public List<DiskHealthStatus> CheckAll()
        {
            var results = new List<DiskHealthStatus>();

            try
            {
                const string script =
                    "Get-CimInstance -Namespace root/wmi -ClassName MSStorageDriver_FailurePredictStatus | " +
                    "Select-Object InstanceName,PredictFailure | ConvertTo-Csv -NoTypeInformation";

                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: 15000);

                if (exitCode != 0) return results;

                foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
                {
                    if (row.Length < 2 || string.IsNullOrWhiteSpace(row[0])) continue;

                    results.Add(new DiskHealthStatus
                    {
                        InstanceName = row[0],
                        PredictFailure = string.Equals(row[1], "True", StringComparison.OrdinalIgnoreCase)
                    });
                }
            }
            catch
            {
                // Unsupported controller/driver - empty result, not an error.
            }

            return results;
        }
    }
}
