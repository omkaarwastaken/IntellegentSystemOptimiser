using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UtilitySuite.CrashAnalyzer.Reliability.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.CrashAnalyzer.Reliability
{
    // Backs Reliability Monitor's own view (perfmon /rel). Known to return empty on some systems/configurations
    // (see research doc) - an empty result here means "no data", not "no problems", and must be presented that
    // way rather than as a clean bill of health.
    // Source: https://learn.microsoft.com/en-us/previous-versions/windows/desktop/racwmiprov/win32-reliabilityrecords
    public class WmiReliabilityHistoryReader : IReliabilityHistoryReader
    {
        public List<ReliabilityRecord> ReadRecent(int days = 7)
        {
            var results = new List<ReliabilityRecord>();

            try
            {
                const string script =
                    "Get-CimInstance Win32_ReliabilityRecords | " +
                    "Select-Object TimeGenerated,SourceName,Message | ConvertTo-Csv -NoTypeInformation";

                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: 20000);

                if (exitCode != 0) return results;

                var cutoff = DateTime.UtcNow.AddDays(-days);

                foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
                {
                    if (row.Length < 3) continue;

                    DateTime.TryParse(row[0], CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal, out var timeGenerated);
                    if (timeGenerated < cutoff) continue;

                    results.Add(new ReliabilityRecord
                    {
                        TimeGeneratedUtc = timeGenerated,
                        SourceName = row[1],
                        Message = row[2]
                    });
                }
            }
            catch
            {
                // Blank Reliability Monitor history is a known occurrence on some systems - not an error.
            }

            return results;
        }
    }
}
