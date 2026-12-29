using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace UtilitySuite.Shared.ProcessSafety
{
    // Read-only questions about running programs. Everything here needs only the most limited access Windows
    // offers, and reports "don't know" (null / empty) rather than guessing when access is refused.
    public static class ProcessQuery
    {
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const uint SnapshotProcesses = 0x2;
        private static readonly IntPtr InvalidHandle = new(-1);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsProcessCritical(IntPtr process, out bool critical);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry entry);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry
        {
            public uint Size;
            public uint Usage;
            public uint ProcessId;
            public IntPtr DefaultHeapId;
            public uint ModuleId;
            public uint Threads;
            public uint ParentProcessId;
            public int PriorityClassBase;
            public uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string ExeFile;
        }

        public static string? GetPath(int processId) => WithProcess(processId, handle =>
        {
            var size = 32768u;
            var path = new StringBuilder((int)size);
            return QueryFullProcessImageName(handle, 0, path, ref size) ? path.ToString() : null;
        });

        public static bool? IsCritical(int processId) => WithProcess<bool?>(processId, handle =>
            IsProcessCritical(handle, out var critical) ? critical : null);

        // When the person using this PC signed in: the start of the oldest program that's still open for them. Taken
        // from the programs because shutting down and turning on again doesn't always reset Windows' own clock.
        public static DateTime? GetSignInTime()
        {
            using var self = Process.GetCurrentProcess();
            DateTime? oldest = null;

            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try
                    {
                        if (process.SessionId != self.SessionId) continue;
                        if (oldest == null || process.StartTime < oldest) oldest = process.StartTime;
                    }
                    catch
                    {
                        // It closed while we were looking, or Windows won't say.
                    }
                }
            }

            return oldest;
        }

        // Which program started which. Keys are process ids, values the id of the program that started them.
        public static Dictionary<int, int> GetParents()
        {
            var parents = new Dictionary<int, int>();
            var snapshot = CreateToolhelp32Snapshot(SnapshotProcesses, 0);
            if (snapshot == InvalidHandle) return parents;

            try
            {
                var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
                for (var more = Process32FirstW(snapshot, ref entry); more; more = Process32NextW(snapshot, ref entry))
                {
                    parents[(int)entry.ProcessId] = (int)entry.ParentProcessId;
                }
            }
            finally
            {
                CloseHandle(snapshot);
            }

            return parents;
        }

        private static T? WithProcess<T>(int processId, Func<IntPtr, T?> query)
        {
            var handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
            if (handle == IntPtr.Zero) return default;

            try
            {
                return query(handle);
            }
            finally
            {
                CloseHandle(handle);
            }
        }
    }
}