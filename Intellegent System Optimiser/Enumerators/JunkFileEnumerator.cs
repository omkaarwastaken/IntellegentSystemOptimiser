using System;
using System.Collections.Generic;
using System.Linq;
using IntellegentSystemOptimiser.Common;

namespace IntellegentSystemOptimiser.Enumerators
{
    public class JunkFileInfo
    {
        public string Path { get; set; } = string.Empty;
        public long Size { get; set; }
        public string SizeHuman => FileSizeFormat.Human(Size);
        public DateTime LastModified { get; set; }

        // True for leftovers in the temporary folder, false for files in Downloads or an extra folder, which
        // the user put there on purpose.
        public bool IsTemporary { get; set; }
    }

    public static class JunkFileEnumerator
    {
        // The same rule Windows' own Disk Cleanup uses. Anything newer may belong to an app that's still
        // running or an installer waiting for a restart - however large it is.
        private const int TempFileMinimumAgeDays = 7;

        private const int PersonalFileOldAgeDays = 90;
        private const long PersonalFileLargeBytes = 100L * 1024 * 1024;

        // Finds leftover temporary files, and old or large personal files worth a second look. Read-only.
        public static List<JunkFileInfo> FindJunkFiles()
        {
            var results = new List<JunkFileInfo>();

            Scan(CleanupFolders.Temp, includeSubfolders: true, isTemporary: true,
                (_, touched) => touched < DateTime.Now.AddDays(-TempFileMinimumAgeDays));

            foreach (var folder in CleanupFolders.Personal())
            {
                // Only files lying loose in Downloads. A subfolder is usually something the user unpacked, such
                // as a portable app, and picking individual old files out of it would break it.
                var includeSubfolders = !string.Equals(folder, CleanupFolders.Downloads, StringComparison.OrdinalIgnoreCase);

                Scan(folder, includeSubfolders, isTemporary: false,
                    (size, touched) => touched < DateTime.Now.AddDays(-PersonalFileOldAgeDays) || size > PersonalFileLargeBytes);
            }

            return results.OrderByDescending(r => r.Size).ThenBy(r => r.LastModified).ToList();

            void Scan(string folder, bool includeSubfolders, bool isTemporary, Func<long, DateTime, bool> isJunk)
            {
                try
                {
                    foreach (var file in SafeFileWalker.EnumerateFiles(folder, includeSubfolders))
                    {
                        try
                        {
                            var touched = SafeFileWalker.LastTouched(file);
                            if (!isJunk(file.Length, touched)) continue;

                            results.Add(new JunkFileInfo
                            {
                                Path = file.FullName,
                                Size = file.Length,
                                LastModified = touched,
                                IsTemporary = isTemporary
                            });
                        }
                        catch
                        {
                            // Removed or changed while we were looking - ignore it.
                        }
                    }
                }
                catch
                {
                    // Folder became unavailable part-way through; keep what we found so far.
                }
            }
        }
    }
}