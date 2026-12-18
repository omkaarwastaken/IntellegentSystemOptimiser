using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IntellegentSystemOptimiser.Common
{
    // Lets extra folders be scanned for junk files, duplicate files, and empty folders without a code
    // change - e.g. a test-data folder, or a project-cache folder worth cleaning up too. The two
    // built-in folders (Temp and Downloads) are always scanned regardless of what's here;
    // this only ever adds to that, and every extra root still goes through the same safety checks
    // (allowed-root containment, protected paths, reparse points) as everything else.
    public static class ScanRootsConfig
    {
        private const string FileName = "ScanRoots.txt";

        public static List<string> GetExtraRoots()
        {
            var path = Path.Combine(AppContext.BaseDirectory, FileName);

            try
            {
                if (!File.Exists(path))
                {
                    File.WriteAllText(path,
                        "# Intelligent System Optimiser - extra folders to scan for junk files, duplicate\n" +
                        "# files, and empty folders, one full path per line. Lines starting with # are ignored.\n" +
                        "# A path that doesn't exist on this machine is just skipped - no error.\n" +
                        "#\n" +
                        "# These are treated like Downloads: only old or large files are listed, and anything\n" +
                        "# you choose goes to the Recycle Bin. Windows and program folders are always refused.\n" +
                        "#\n" +
                        "# To add a folder, put it on a line of its own without the #. For example:\n" +
                        @"# C:\TestJunk" + "\n");
                }

                return File.ReadAllLines(path)
                    .Select(l => l.Trim())
                    .Where(l => l.Length > 0 && !l.StartsWith("#"))
                    .Where(Directory.Exists)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }
    }
}
