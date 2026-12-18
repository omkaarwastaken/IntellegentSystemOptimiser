using System;
using System.IO;
using System.Runtime.InteropServices;

namespace UtilitySuite.Shared.Safety
{
    // Moves a file or folder to the Recycle Bin, so the user can always change their mind.
    public static class RecycleBin
    {
        private const uint DeleteOperation = 0x3;
        private const ushort AllowUndo = 0x40;
        private const ushort NoConfirmation = 0x10;
        private const ushort Silent = 0x4;
        private const ushort NoErrorDialogs = 0x400;

        // If a drive has no Recycle Bin, Windows would normally delete the file for good without a word. This
        // makes it ask the user first instead.
        private const ushort WarnIfPermanent = 0x4000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileOperation
        {
            public IntPtr Window;
            public uint Operation;
            public string From;
            public string? To;
            public ushort Flags;
            public bool AnyCancelled;
            public IntPtr NameMappings;
            public string? ProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperationW(ref FileOperation operation);

        public static void Send(string path)
        {
            var fullPath = Path.GetFullPath(path);

            // Windows treats * and ? here as "every matching file". They can't appear in a real file name, so
            // seeing one means something is wrong - stop rather than delete more than was asked for.
            if (fullPath.IndexOfAny(new[] { '*', '?', '\0' }) >= 0)
            {
                throw new ArgumentException("Not a single file or folder.", nameof(path));
            }

            // The structure has a different layout in 32-bit processes; this app is only built for 64-bit.
            if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException();

            var operation = new FileOperation
            {
                Operation = DeleteOperation,
                From = fullPath + "\0\0",
                Flags = AllowUndo | NoConfirmation | Silent | NoErrorDialogs | WarnIfPermanent
            };

            var error = SHFileOperationW(ref operation);
            if (error != 0 || operation.AnyCancelled || File.Exists(fullPath) || Directory.Exists(fullPath))
            {
                throw new IOException($"Could not be moved to the Recycle Bin (code {error}).");
            }
        }
    }
}