using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IntellegentSystemOptimiser.Common;

namespace IntellegentSystemOptimiser.Enumerators
{
    public class EmptyFolderInfo
    {
        public string Path { get; set; } = string.Empty;
        public bool IsTemporary { get; set; }
    }

    public static class EmptyFolderEnumerator
    {
        // Apps often create a folder a moment before filling it, so give them a week.
        private const int MinimumAgeDays = 7;

        // Finds folders with no files anywhere inside them. Read-only.
        public static List<EmptyFolderInfo> FindEmptyFolders()
        {
            var results = new List<EmptyFolderInfo>();

            foreach (var root in CleanupFolders.All())
            {
                try
                {
                    if (!Directory.Exists(root)) continue;

                    foreach (var folder in new DirectoryInfo(root).EnumerateDirectories())
                    {
                        FindEmpty(folder, results);
                    }
                }
                catch
                {
                    // Folder unavailable - nothing to report there.
                }
            }

            return results;
        }

        // An empty folder is reported once; any empty folders nested inside it go with it.
        private static void FindEmpty(DirectoryInfo folder, List<EmptyFolderInfo> results)
        {
            try
            {
                if ((folder.Attributes & (FileAttributes.ReparsePoint | FileAttributes.System)) != 0) return;

                if (IsFullyEmpty(folder))
                {
                    if (SafeFileWalker.LastTouched(folder) < DateTime.Now.AddDays(-MinimumAgeDays))
                    {
                        results.Add(new EmptyFolderInfo
                        {
                            Path = folder.FullName,
                            IsTemporary = CleanupFolders.IsTemporary(folder.FullName)
                        });
                    }

                    return;
                }

                foreach (var subfolder in folder.EnumerateDirectories())
                {
                    FindEmpty(subfolder, results);
                }
            }
            catch
            {
                // Not allowed to look inside - leave it alone.
            }
        }

        // A link to another folder counts as content: what it points to isn't ours to remove.
        public static bool IsFullyEmpty(DirectoryInfo folder)
        {
            try
            {
                return folder.EnumerateFileSystemInfos().All(item =>
                    item is DirectoryInfo subfolder
                    && (subfolder.Attributes & FileAttributes.ReparsePoint) == 0
                    && IsFullyEmpty(subfolder));
            }
            catch
            {
                return false;
            }
        }
    }
}