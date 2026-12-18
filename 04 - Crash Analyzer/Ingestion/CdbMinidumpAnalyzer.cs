using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UtilitySuite.CrashAnalyzer.Ingestion.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.CrashAnalyzer.Ingestion
{
    // Shells out to cdb.exe (Debugging Tools for Windows, part of the free Windows SDK) rather than
    // re-implementing minidump parsing over DbgHelp.dll - this reuses Microsoft's own, constantly-updated
    // !analyze heuristics instead of trying to duplicate them. Requires the Windows SDK Debugging Tools to be
    // installed; if cdb.exe isn't found, Analyze reports that clearly rather than throwing.
    // Symbol resolution needs network access to Microsoft's symbol server on first use per symbol - _NT_SYMBOL_PATH
    // points at a local cache directory so repeated runs don't re-download every time.
    // Source: https://learn.microsoft.com/en-us/windows/win32/dxtecharts/crash-dump-analysis
    public class CdbMinidumpAnalyzer : IMinidumpAnalyzer
    {
        private static readonly string[] CommonCdbPaths =
        {
            @"C:\Program Files (x86)\Windows Kits\10\Debuggers\x64\cdb.exe",
            @"C:\Program Files\Windows Kits\10\Debuggers\x64\cdb.exe"
        };

        private static readonly Regex BugCheckRegex = new(@"BugCheck ([0-9A-Fa-f]+)", RegexOptions.Compiled);
        private static readonly Regex ImageNameRegex = new(@"IMAGE_NAME:\s*(\S+)", RegexOptions.Compiled);
        private static readonly Regex BucketIdRegex = new(@"BUCKET_ID:\s*(\S+)", RegexOptions.Compiled);

        public MinidumpSummary Analyze(string dumpPath)
        {
            var summary = new MinidumpSummary { DumpPath = dumpPath };

            if (!File.Exists(dumpPath))
            {
                summary.Message = "Dump file not found.";
                return summary;
            }

            var cdbPath = ResolveCdbPath();
            if (cdbPath == null)
            {
                summary.AnalyzerAvailable = false;
                summary.Message =
                    "Requires user to install the \"Debugging Tools for Windows\" component (provides cdb.exe) " +
                    "before this dump can be analyzed. Install it from the Windows SDK installer - download page: " +
                    "https://learn.microsoft.com/windows-hardware/drivers/debugger/debugger-download-tools - then " +
                    "re-run this report; no restart of UtilitySuite is needed.";
                return summary;
            }

            summary.AnalyzerAvailable = true;

            var symbolPath = Environment.GetEnvironmentVariable("_NT_SYMBOL_PATH")
                ?? @"srv*C:\SymbolCache*https://msdl.microsoft.com/download/symbols";
            Environment.SetEnvironmentVariable("_NT_SYMBOL_PATH", symbolPath);

            var (exitCode, stdOut, stdErr) = ProcessRunner.Run(
                cdbPath,
                new[] { "-z", dumpPath, "-c", "!analyze -v; q" },
                timeoutMs: 120000);

            summary.RawAnalysis = stdOut;

            if (exitCode != 0 && string.IsNullOrWhiteSpace(stdOut))
            {
                summary.Message = $"cdb.exe did not produce output (exit {exitCode}): {stdErr}";
                return summary;
            }

            var bugCheckMatch = BugCheckRegex.Match(stdOut);
            if (bugCheckMatch.Success && uint.TryParse(bugCheckMatch.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out var code))
            {
                summary.BugCheckCode = code;
            }

            var imageMatch = ImageNameRegex.Match(stdOut);
            if (imageMatch.Success) summary.FaultingModule = imageMatch.Groups[1].Value;

            var bucketMatch = BucketIdRegex.Match(stdOut);
            if (bucketMatch.Success) summary.BucketId = bucketMatch.Groups[1].Value;

            summary.Message = "Analyzed successfully.";
            return summary;
        }

        private static string? ResolveCdbPath()
        {
            foreach (var path in CommonCdbPaths)
            {
                if (File.Exists(path)) return path;
            }

            var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            return pathEnv.Split(Path.PathSeparator)
                .Select(dir => Path.Combine(dir.Trim('"'), "cdb.exe"))
                .FirstOrDefault(File.Exists);
        }
    }
}
