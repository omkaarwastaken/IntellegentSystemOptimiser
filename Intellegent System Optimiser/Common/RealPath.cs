using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace IntellegentSystemOptimiser.Common
{
    // Asks Windows where a path really leads once every link, shortcut name (C:\PROGRA~1) and substituted
    // drive letter has been followed.
    public static class RealPath
    {
        private const uint ShareAll = 0x7;
        private const uint OpenExisting = 3;
        private const uint BackupSemantics = 0x02000000; // required to open folders

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, uint size, uint flags);

        // True only if the path is exactly what it appears to be. False if it leads anywhere else, or if
        // Windows won't say.
        public static bool IsGenuine(string fullPath)
        {
            using var handle = CreateFileW(fullPath, 0, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics, IntPtr.Zero);
            if (handle.IsInvalid) return false;

            var buffer = new StringBuilder(32768);
            var length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Capacity, 0);
            if (length == 0 || length >= buffer.Capacity) return false;

            var actual = buffer.ToString();
            if (actual.StartsWith(@"\\?\", StringComparison.Ordinal)) actual = actual[4..];

            return string.Equals(
                actual.TrimEnd(Path.DirectorySeparatorChar),
                fullPath.TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        }
    }
}