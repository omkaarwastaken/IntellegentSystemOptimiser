using System;
using System.Collections.Generic;
using System.IO;

namespace IntellegentSystemOptimiser.Common
{
    // Lists files without ever leaving the folder it was given. .NET's ordinary recursive listing follows
    // folder links, so a link inside Temp pointing at Documents would make Documents look like temporary files.
    public static class SafeFileWalker
    {
        // Set on cloud files (OneDrive and similar) that aren't actually on this PC; opening one downloads it.
        private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;

        public static IEnumerable<FileInfo> EnumerateFiles(string folder, bool includeSubfolders)
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = includeSubfolders,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Offline | RecallOnDataAccess
            };

            return Directory.Exists(folder)
                ? new DirectoryInfo(folder).EnumerateFiles("*", options)
                : Array.Empty<FileInfo>();
        }

        // When the file last arrived or changed on this PC, whichever is later. "Modified" alone is misleading:
        // a file unzipped this morning can carry a modified date from years ago.
        public static DateTime LastTouched(FileSystemInfo item) =>
            item.CreationTime > item.LastWriteTime ? item.CreationTime : item.LastWriteTime;
    }
}