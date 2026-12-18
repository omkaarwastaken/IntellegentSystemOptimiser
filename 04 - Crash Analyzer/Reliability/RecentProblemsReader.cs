using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UtilitySuite.CrashAnalyzer.Reliability.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.CrashAnalyzer.Reliability
{
    // What has gone wrong lately, from Windows' own event logs. Unlike reading crash dumps this needs neither
    // administrator rights nor Microsoft's debugging tools. Read-only.
    public class RecentProblemsReader
    {
        private static readonly Regex FirstHexNumber = new("0x([0-9A-Fa-f]+)", RegexOptions.Compiled);

        // Returns null if the logs couldn't be read, so the caller can say so rather than report "no problems".
        public RecentProblems? Read(int days)
        {
            var script =
                "$ErrorActionPreference = 'Stop'; " +
                $"$since = (Get-Date).AddDays(-{days.ToString(CultureInfo.InvariantCulture)}); " +
                "function Find($kind, $log, $source, $id) { " +
                "  try { Get-WinEvent -FilterHashtable @{ LogName = $log; ProviderName = $source; Id = $id; StartTime = $since } | " +
                "    ForEach-Object { [PSCustomObject]@{ Kind = $kind; Detail = [string]$_.Properties[0].Value } } } " +
                "  catch { if ($_.FullyQualifiedErrorId -notlike 'NoMatchingEventsFound*') { throw } } } " +
                "@( Find 'BlueScreen' 'System' 'Microsoft-Windows-WER-SystemErrorReporting' 1001; " +
                "   Find 'Shutdown' 'System' 'Microsoft-Windows-Kernel-Power' 41; " +
                "   Find 'App' 'Application' 'Application Error' 1000 ) | ConvertTo-Csv -NoTypeInformation";

            try
            {
                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: 30000);

                if (exitCode != 0) return null;

                var rows = CsvUtil.Parse(stdOut).Skip(1).Where(row => row.Length >= 2).ToLookup(row => row[0], row => row[1]);
                var blueScreens = rows["BlueScreen"].Select(ParseCode).ToList();

                return new RecentProblems
                {
                    BlueScreenCodes = blueScreens,
                    // Windows also logs a "shutdown" for each blue screen; don't count the same event twice.
                    SuddenShutdowns = Math.Max(0, rows["Shutdown"].Count() - blueScreens.Count),
                    AppCrashes = rows["App"]
                        .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
                        .Select(group => (group.Key, group.Count()))
                        .OrderByDescending(crash => crash.Item2)
                        .ToList()
                };
            }
            catch
            {
                return null;
            }
        }

        private static uint? ParseCode(string detail)
        {
            var match = FirstHexNumber.Match(detail);
            return match.Success && uint.TryParse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)
                ? code
                : null;
        }
    }
}