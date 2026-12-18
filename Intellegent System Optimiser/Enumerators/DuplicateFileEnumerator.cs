using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using IntellegentSystemOptimiser.Common;

namespace IntellegentSystemOptimiser.Enumerators
{
    public class DuplicateFileInfo
    {
        public string Path { get; set; } = string.Empty;
        public long Size { get; set; }
        public string SizeHuman => FileSizeFormat.Human(Size);
        public DateTime LastModified { get; set; }

        // The copy being kept - this file is a byte-for-byte duplicate of it.
        public string OriginalPath { get; set; } = string.Empty;
    }

    public static class DuplicateFileEnumerator
    {
        // Finds exact copies sitting next to the original in the same folder - the "photo (1).jpg" you get from
        // downloading something twice. Compared by content, not just name or size. Read-only.
        //
        // Copies in *different* folders are ignored, because programs often need their own copy of a file. And
        // temporary files are never compared with personal ones: the temporary "original" would be cleaned up
        // as a leftover while the personal copy was removed as a duplicate, losing both.
        public static List<DuplicateFileInfo> FindDuplicateFiles()
        {
            var files = new List<FileInfo>();
            foreach (var folder in CleanupFolders.Personal())
            {
                try
                {
                    var includeSubfolders = !string.Equals(folder, CleanupFolders.Downloads, StringComparison.OrdinalIgnoreCase);
                    files.AddRange(SafeFileWalker.EnumerateFiles(folder, includeSubfolders));
                }
                catch
                {
                    // Folder unavailable - nothing to compare there.
                }
            }

            return files
                .Where(file => file.Length > 0)
                .GroupBy(file => (Folder: file.DirectoryName?.ToLowerInvariant(), file.Length))
                .Where(sameSize => sameSize.Count() > 1)
                .SelectMany(sameSize => sameSize.GroupBy(TryComputeHash))
                .Where(sameContent => sameContent.Key != null && sameContent.Count() > 1)
                .SelectMany(ToDuplicates)
                .OrderByDescending(duplicate => duplicate.Size)
                .ToList();
        }

        private static IEnumerable<DuplicateFileInfo> ToDuplicates(IEnumerable<FileInfo> copies)
        {
            var oldestFirst = copies
                .OrderBy(SafeFileWalker.LastTouched)
                .ThenBy(file => file.Name.Length)
                .ToList();

            return oldestFirst.Skip(1).Select(copy => new DuplicateFileInfo
            {
                Path = copy.FullName,
                Size = copy.Length,
                LastModified = SafeFileWalker.LastTouched(copy),
                OriginalPath = oldestFirst[0].FullName
            });
        }

        private static string? TryComputeHash(FileInfo file)
        {
            try
            {
                using var sha256 = SHA256.Create();
                using var stream = file.OpenRead();
                return Convert.ToHexString(sha256.ComputeHash(stream));
            }
            catch
            {
                return null; // Locked or unreadable right now - skip rather than guess.
            }
        }
    }
}