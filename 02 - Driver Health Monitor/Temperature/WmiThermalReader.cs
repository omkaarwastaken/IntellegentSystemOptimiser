using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UtilitySuite.DriverHealthMonitor.Temperature.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.DriverHealthMonitor.Temperature
{
    // Baseline temperature source: ACPI thermal zones via WMI's root\wmi namespace. This is built into Windows
    // (no extra dependency) but many OEM boards don't populate it meaningfully or expose only one generic zone.
    //
    // For real per-component (CPU package, GPU, per-core, motherboard EC) sensor data, integrate
    // LibreHardwareMonitor (https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) as an embedded
    // library instead - it aggregates CPU/GPU/EC/disk sensors through vendor APIs (NVAPI/ADL) and a maintained
    // WinRing0 fork for EC access. See the research doc's safety note on pinning that dependency to a current,
    // signed build.
    // TODO: add a LibreHardwareMonitor-backed IThermalReader; keep this WMI reader as the no-extra-dependency
    // fallback when that library isn't available.
    public class WmiThermalReader : IThermalReader
    {
        public List<ThermalReading> ReadZones()
        {
            var results = new List<ThermalReading>();

            try
            {
                const string script =
                    "Get-CimInstance -Namespace root/wmi -ClassName MSAcpi_ThermalZoneTemperature | " +
                    "Select-Object InstanceName,CurrentTemperature | ConvertTo-Csv -NoTypeInformation";

                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: 15000);

                if (exitCode != 0) return results;

                foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
                {
                    if (row.Length < 2 || string.IsNullOrWhiteSpace(row[0])) continue;

                    double? celsius = null;
                    if (double.TryParse(row[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var tenthsKelvin))
                    {
                        // MSAcpi_ThermalZoneTemperature reports tenths of a Kelvin.
                        celsius = Math.Round((tenthsKelvin / 10.0) - 273.15, 1);
                    }

                    results.Add(new ThermalReading { ZoneName = row[0], TemperatureCelsius = celsius });
                }
            }
            catch
            {
                // Many systems simply don't expose this class - an empty list is the correct "no data" result.
            }

            return results;
        }
    }
}
