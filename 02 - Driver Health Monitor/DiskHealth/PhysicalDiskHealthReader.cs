using System;
using System.Collections.Generic;
using System.Linq;
using UtilitySuite.DriverHealthMonitor.DiskHealth.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.DriverHealthMonitor.DiskHealth
{
    // Windows' own overall verdict on each drive. Unlike SmartFailurePredictor this works without administrator
    // rights and covers modern NVMe drives. An empty result means "couldn't tell", never "healthy".
    public class PhysicalDiskHealthReader : IDiskFailurePredictor
    {
        public List<DiskHealthStatus> CheckAll()
        {
            try
            {
                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[]
                    {
                        "-NoProfile", "-Command",
                        "Get-PhysicalDisk | Select-Object FriendlyName,HealthStatus | ConvertTo-Csv -NoTypeInformation"
                    },
                    timeoutMs: 30000);

                if (exitCode != 0) return new List<DiskHealthStatus>();

                return CsvUtil.Parse(stdOut).Skip(1)
                    .Where(row => row.Length >= 2 && row[1] is "Healthy" or "Warning" or "Unhealthy")
                    .Select(row => new DiskHealthStatus { InstanceName = row[0], PredictFailure = row[1] != "Healthy" })
                    .ToList();
            }
            catch
            {
                return new List<DiskHealthStatus>();
            }
        }
    }
}