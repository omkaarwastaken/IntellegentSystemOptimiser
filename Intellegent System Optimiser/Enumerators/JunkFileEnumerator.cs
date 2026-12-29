using System;
using System.Collections.Generic;
using System.Linq;
using IntellegentSystemOptimiser.Common;
using UtilitySuite.Shared.ProcessSafety;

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

        // Some apps leave gigabytes behind every day, so newer files count as well once it's clear that nothing
        // needs them. See IsAbandoned.
        private const int AbandonedMinimumAgeDays = 1;

        private const int PersonalFileOldAgeDays = 90;
        private const long PersonalFileLargeBytes = 100L * 1024 * 1024;

        // Finds leftover temporary files, and old or large personal files worth a second look. Read-only.
        public static List<JunkFileInfo> FindJunkFiles() =>
            FindJunkFiles(ProcessQuery.GetSignInTime() ?? DateTime.MinValue);

        public static List<JunkFileInfo> FindJunkFiles(DateTime signedIn)
        {
            var results = new List<JunkFileInfo>();

            var temporary = new List<JunkFileInfo>();
            var sawEverything = Scan(CleanupFolders.Temp, includeSubfolders: true, isTemporary: true, (_, _) => true, temporary);

            foreach (var item in temporary.GroupBy(file => TopLevelName(file.Path), StringComparer.OrdinalIgnoreCase))
            {
                var isAbandoned = sawEverything && IsAbandoned(item, signedIn);
                results.AddRange(item.Where(file => isAbandoned || file.LastModified < DateTime.Now.AddDays(-TempFileMinimumAgeDays)));
            }

            foreach (var folder in CleanupFolders.Personal())
            {
                // Only files lying loose in Downloads. A subfolder is usually something the user unpacked, such
                // as a portable app, and picking individual old files out of it would break it.
                var includeSubfolders = !string.Equals(folder, CleanupFolders.Downloads, StringComparison.OrdinalIgnoreCase);

                Scan(folder, includeSubfolders, isTemporary: false,
                    (size, touched) => touched < DateTime.Now.AddDays(-PersonalFileOldAgeDays) || size > PersonalFileLargeBytes, results);
            }

            return results.OrderByDescending(r => r.Size).ThenBy(r => r.LastModified).ToList();

            // False if it had to stop part-way.
            bool Scan(string folder, bool includeSubfolders, bool isTemporary, Func<long, DateTime, bool> isJunk, List<JunkFileInfo> found)
            {
                try
                {
                    foreach (var file in SafeFileWalker.EnumerateFiles(folder, includeSubfolders))
                    {
                        try
                        {
                            var touched = SafeFileWalker.LastTouched(file);
                            if (!isJunk(file.Length, touched)) continue;

                            found.Add(new JunkFileInfo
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

                    return true;
                }
                catch
                {
                    // Folder became unavailable part-way through; keep what we found so far.
                    return false;
                }
            }
        }

        // Signing out closes a person's apps, so nothing that's open now can have made files from before they last
        // signed in. One newer file is enough to keep the whole folder: an app is still using it.
        private static bool IsAbandoned(IEnumerable<JunkFileInfo> item, DateTime signedIn)
        {
            var dayAgo = DateTime.Now.AddDays(-AbandonedMinimumAgeDays);
            var latest = signedIn < dayAgo ? signedIn : dayAgo;
            return item.All(file => file.LastModified < latest);
        }

        // The file or folder directly inside Temp that this file belongs to.
        private static string TopLevelName(string path) =>
            System.IO.Path.GetRelativePath(CleanupFolders.Temp, path).Split(System.IO.Path.DirectorySeparatorChar)[0];
    }
}