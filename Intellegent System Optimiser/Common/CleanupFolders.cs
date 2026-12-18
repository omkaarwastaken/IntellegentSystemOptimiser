using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IntellegentSystemOptimiser.Common
{
    // The only places cleanup ever looks. One list, used by the scanners and the safety checks alike, so it
    // isn't possible to scan somewhere that the safety checks don't know about.
    //
    // C:\Windows\Temp is deliberately not here: it belongs to Windows and to installers that may still need it.
    public static class CleanupFolders
    {
        // The user's own temporary folder. Built from the real AppData location rather than the TEMP
        // environment variable, because any program can point that variable somewhere else.
        public static string Temp { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp");

        public static string Downloads { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        // Folders holding things the user chose to keep. Never cleaned automatically, and anything the user
        // does pick goes to the Recycle Bin.
        public static List<string> Personal() =>
            new[] { Downloads }.Concat(ScanRootsConfig.GetExtraRoots())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        public static List<string> All() => new[] { Temp }.Concat(Personal()).ToList();

        public static bool IsTemporary(string path) =>
            Path.GetFullPath(path).StartsWith(Temp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}