using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UtilitySuite.CrashAnalyzer.Ingestion
{
    // Single source of truth for where minidumps live, shared by Crash Analyzer's own listing and by
    // Driver Health Monitor's crash/driver correlation - two distinct sources, not one: C:\Windows\Minidump
    // is where the kernel writes bugcheck (BSOD) dumps. Ordinary application crashes never land there -
    // they go through Windows Error Reporting instead, which (once LocalDumps is enabled) writes to
    // %LOCALAPPDATA%\CrashDumps.
    public static class MinidumpLocator
    {
        public const string KernelMinidumpFolder = @"C:\Windows\Minidump";

        public static readonly string WerLocalDumpsFolder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps");

        public static IReadOnlyList<(string Label, string Folder)> KnownFolders { get; } = new[]
        {
            ("kernel/BSOD", KernelMinidumpFolder),
            ("app crash (WER LocalDumps)", WerLocalDumpsFolder)
        };

        public static List<string> FindDumps(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return new List<string>();
                return Directory.GetFiles(folder, "*.dmp").OrderByDescending(File.GetLastWriteTimeUtc).ToList();
            }
            catch
            {
                return new List<string>();
            }
        }
    }
}
