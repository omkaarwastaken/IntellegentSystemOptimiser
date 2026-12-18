using System;
using System.Collections.Generic;
using System.Linq;
using UtilitySuite.DriverHealthMonitor.Inventory.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.DriverHealthMonitor.Inventory
{
    // Enumerates installed drivers via Win32_PnPSignedDriver (WMI). Note this reflects what's *installed*,
    // not necessarily the newest available version - WMI's own DriverVersion/DriverDate can lag behind what a
    // vendor currently ships. Cross-check anything user-facing against `pnputil /enum-drivers` and, for the
    // handful of components that matter most (GPU/chipset/NIC), the vendor's own release notes.
    // Source: https://learn.microsoft.com/en-us/previous-versions/windows/desktop/whqlprov/win32-pnpsigneddriver
    public class DriverInventoryScanner : IDriverInventoryScanner
    {
        public List<DriverInfo> ScanInstalledDrivers()
        {
            var results = new List<DriverInfo>();

            try
            {
                const string script =
                    "Get-CimInstance Win32_PnPSignedDriver | " +
                    "Where-Object { $_.DeviceName } | " +
                    "Select-Object DeviceName,DeviceClass,Manufacturer,DriverVersion,DriverDate,InfName,IsSigned,DriverName,DriverProviderName,HardWareID | " +
                    "ConvertTo-Csv -NoTypeInformation";

                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: 30000);

                if (exitCode != 0) return results;

                foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
                {
                    if (row.Length < 10 || string.IsNullOrWhiteSpace(row[0])) continue;

                    results.Add(new DriverInfo
                    {
                        DeviceName = row[0],
                        DeviceClass = row[1],
                        Manufacturer = row[2],
                        DriverVersion = row[3],
                        DriverDate = row[4],
                        InfName = row[5],
                        IsSigned = string.Equals(row[6], "True", StringComparison.OrdinalIgnoreCase),
                        DriverName = row[7],
                        DriverProviderName = row[8],
                        HardwareId = row[9]
                    });
                }
            }
            catch
            {
                // Read-only best-effort: an empty result is safer than throwing out of a discovery command.
            }

            return results;
        }
    }
}
