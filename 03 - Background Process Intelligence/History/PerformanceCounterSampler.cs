using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UtilitySuite.BackgroundProcessIntelligence.History.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.BackgroundProcessIntelligence.History
{
    // Samples via PowerShell's Get-Counter cmdlet (a thin wrapper over the native PDH API) rather than the
    // System.Diagnostics.PerformanceCounter class, which requires a separate NuGet package on modern .NET and
    // would break this suite's no-extra-dependency convention. Counter paths use a trailing "*" to catch every
    // instance of a same-named process (e.g. multiple chrome.exe) and sums them into one series.
    // Note: `% Processor Time` is normalized to 100% per core (same convention as classic Task Manager), so a
    // busy multi-threaded process on an 8-core machine can read well above 100%.
    // Reference: https://learn.microsoft.com/en-us/windows/win32/api/pdh/ (native API this cmdlet wraps)
    public class PerformanceCounterSampler : IProcessPerformanceSampler
    {
        public List<ProcessUsageSample> Sample(string processName, int intervalSeconds, int durationSeconds)
        {
            var results = new List<ProcessUsageSample>();
            var maxSamples = Math.Max(1, durationSeconds / Math.Max(1, intervalSeconds));
            var safeName = processName.Replace("'", "''");

            var script =
                $"$cpu = Get-Counter -Counter \"\\Process({safeName}*)\\% Processor Time\" -SampleInterval {intervalSeconds} -MaxSamples {maxSamples} -ErrorAction SilentlyContinue; " +
                $"$mem = Get-Counter -Counter \"\\Process({safeName}*)\\Working Set\" -SampleInterval 1 -MaxSamples 1 -ErrorAction SilentlyContinue; " +
                "$cpuSamples = $cpu.CounterSamples | Group-Object Timestamp | ForEach-Object { [PSCustomObject]@{ Timestamp = $_.Name; CpuPercent = ($_.Group | Measure-Object CookedValue -Sum).Sum } }; " +
                "$memTotal = ($mem.CounterSamples | Measure-Object CookedValue -Sum).Sum; " +
                "$cpuSamples | Select-Object Timestamp,CpuPercent,@{N='WorkingSetBytes';E={$memTotal}} | ConvertTo-Csv -NoTypeInformation";

            var (exitCode, stdOut, _) = ProcessRunner.Run(
                "powershell.exe",
                new[] { "-NoProfile", "-Command", script },
                timeoutMs: (durationSeconds + 15) * 1000);

            if (exitCode != 0) return results;

            foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
            {
                if (row.Length < 3) continue;

                DateTime.TryParse(row[0], CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal, out var timestamp);
                float.TryParse(row[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var cpu);
                long.TryParse(row[2], NumberStyles.Any, CultureInfo.InvariantCulture, out var workingSet);

                results.Add(new ProcessUsageSample
                {
                    TimestampUtc = timestamp,
                    CpuPercent = cpu,
                    WorkingSetBytes = workingSet
                });
            }

            return results;
        }
    }
}
