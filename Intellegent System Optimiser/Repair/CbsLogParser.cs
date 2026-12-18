using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace IntellegentSystemOptimiser.Repair
{
    public class CbsLogParser : ICbsLogParser
    {
        private static readonly Regex TimestampRegex = new Regex(
            @"^(?<date>\d{4}-\d{2}-\d{2})\s+(?<time>\d{2}:\d{2}:\d{2}(?:,\d{3})?)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex QuotedPathRegex = new Regex(
            "\"(?<path>(?:[A-Za-z]:\\\\|\\\\\\\\)[^\"]+)\"",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex PathRegex = new Regex(
            @"(?<path>(?:[A-Za-z]:\\|\\\\)[^\s\]]+)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public IReadOnlyList<RepairFinding> ParseFindings(DateTimeOffset since, string? logPath = null)
        {
            var results = new List<RepairFinding>();
            var path = string.IsNullOrWhiteSpace(logPath)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs", "CBS", "CBS.log")
                : logPath;

            if (!File.Exists(path))
            {
                return results;
            }

            foreach (var line in File.ReadLines(path))
            {
                if (!TryGetTimestamp(line, out var timestamp))
                {
                    continue;
                }

                if (timestamp < since)
                {
                    continue;
                }

                if (!TryClassify(line, out var category))
                {
                    continue;
                }

                results.Add(new RepairFinding
                {
                    Category = category,
                    FilePath = TryExtractPath(line),
                    Message = line.Trim(),
                    LoggedAt = timestamp
                });
            }

            return results
                .OrderBy(f => f.LoggedAt)
                .ThenBy(f => f.FilePath)
                .ToList();
        }

        private static bool TryGetTimestamp(string line, out DateTimeOffset timestamp)
        {
            timestamp = default;

            var match = TimestampRegex.Match(line);
            if (!match.Success)
            {
                return false;
            }

            var value = $"{match.Groups["date"].Value} {match.Groups["time"].Value}";
            var formats = new[] { "yyyy-MM-dd HH:mm:ss,fff", "yyyy-MM-dd HH:mm:ss" };
            return DateTimeOffset.TryParseExact(
                value,
                formats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out timestamp);
        }

        private static bool TryClassify(string line, out RepairFindingCategory category)
        {
            category = RepairFindingCategory.Informational;

            var normalized = line.ToLowerInvariant();
            if (normalized.Contains("cannot repair") || normalized.Contains("could not repair") || normalized.Contains("unable to repair"))
            {
                category = RepairFindingCategory.StillBroken;
                return true;
            }

            if (normalized.Contains("successfully repaired") || normalized.Contains("repairing") || normalized.Contains("repaired") || normalized.Contains("restored"))
            {
                category = RepairFindingCategory.Repaired;
                return true;
            }

            return false;
        }

        private static string? TryExtractPath(string line)
        {
            var quoted = QuotedPathRegex.Match(line);
            if (quoted.Success)
            {
                return quoted.Groups["path"].Value;
            }

            var match = PathRegex.Match(line);
            return match.Success ? match.Groups["path"].Value : null;
        }
    }
}