using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UtilitySuite.CrashAnalyzer.EventLogs.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.CrashAnalyzer.EventLogs
{
    // Uses PowerShell's Get-WinEvent rather than the System.Diagnostics.Eventing.Reader API, which requires a
    // separate NuGet package (System.Diagnostics.EventLog) on modern .NET - this keeps the suite's convention
    // of no extra dependencies beyond what ships with Windows. Correlates WER bug-check reports (System, ID
    // 1001), unexpected shutdowns (System, Kernel-Power ID 41), and application crashes (Application, ID 1000).
    public class WindowsEventLogCorrelator : IEventLogCorrelator
    {
        public List<EventLogEntrySummary> FindNear(DateTime crashTimeUtc, int windowMinutes = 5)
        {
            var results = new List<EventLogEntrySummary>();

            var start = crashTimeUtc.AddMinutes(-windowMinutes).ToString("o");
            var end = crashTimeUtc.AddMinutes(windowMinutes).ToString("o");

            var script =
                "$filters = @(" +
                $"@{{LogName='System'; Id=1001,41; StartTime=[DateTime]'{start}'; EndTime=[DateTime]'{end}'}}, " +
                $"@{{LogName='Application'; Id=1000; StartTime=[DateTime]'{start}'; EndTime=[DateTime]'{end}'}}" +
                "); " +
                "$filters | ForEach-Object { Get-WinEvent -FilterHashtable $_ -ErrorAction SilentlyContinue } | " +
                "Select-Object LogName,Id,TimeCreated,Message | ConvertTo-Csv -NoTypeInformation";

            var (exitCode, stdOut, _) = ProcessRunner.Run(
                "powershell.exe",
                new[] { "-NoProfile", "-Command", script },
                timeoutMs: 30000);

            if (exitCode != 0) return results;

            foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
            {
                if (row.Length < 4 || !int.TryParse(row[1], out var eventId)) continue;

                DateTime.TryParse(row[2], CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal, out var timeCreated);

                results.Add(new EventLogEntrySummary
                {
                    LogName = row[0],
                    EventId = eventId,
                    TimeCreatedUtc = timeCreated,
                    Message = row[3]
                });
            }

            return results;
        }
    }
}
