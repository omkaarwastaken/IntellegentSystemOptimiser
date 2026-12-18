using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace UtilitySuite.Shared.ProcessSafety
{
    // The only place in the suite that closes a program: politely first (WM_CLOSE), and by force only if the
    // caller has already got the user's separate confirmation for that.
    //
    // It checks SystemProcessGuard itself rather than trusting callers to have done so. Windows, security,
    // driver and unidentified processes are refused here no matter which screen or menu asked.
    public static class GracefulProcessTerminator
    {
        private const uint WM_CLOSE = 0x0010;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        public static ProcessCloseResult Close(int pid, string processName, bool allowForceKill, TimeSpan? gracefulTimeout = null, DateTime? startedUtc = null)
        {
            var timeout = gracefulTimeout ?? TimeSpan.FromSeconds(5);
            var result = new ProcessCloseResult { Pid = pid, ProcessName = processName };

            try
            {
                using var process = FindProcess(pid);
                if (process == null || !IsSameProcess(process, processName, startedUtc))
                {
                    result.Outcome = ProcessCloseOutcome.ClosedGracefully;
                    result.Message = "Already closed.";
                    return result;
                }

                var protection = SystemProcessGuard.Check(process);
                if (protection != ProtectionReason.None)
                {
                    result.Outcome = ProcessCloseOutcome.Protected;
                    result.Message = $"Left alone: protected ({protection}).";
                    return result;
                }

                var windowHandles = FindWindowsForProcess(pid);
                var closedGracefully = false;

                if (windowHandles.Count > 0)
                {
                    foreach (var hwnd in windowHandles)
                    {
                        PostMessage(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    }

                    closedGracefully = WaitForExit(pid, timeout);
                }

                if (closedGracefully)
                {
                    result.Outcome = ProcessCloseOutcome.ClosedGracefully;
                    result.Message = "Closed gracefully via WM_CLOSE.";
                }
                else if (allowForceKill)
                {
                    // Holding the handle stops Windows giving this id to another program, so what we check
                    // here is guaranteed to be what we close on the next line.
                    _ = process.SafeHandle;
                    if (!process.HasExited && IsSameProcess(process, processName, startedUtc)) process.Kill();
                    result.Outcome = ProcessCloseOutcome.ForceKilled;
                    result.Message = windowHandles.Count > 0
                        ? "Graceful close did not respond in time; force-terminated after confirmation."
                        : "No window to close gracefully; force-terminated after confirmation.";
                }
                else
                {
                    result.Outcome = ProcessCloseOutcome.LeftRunning;
                    result.Message = "Left running: graceful close was not possible or did not respond, and force-termination was not confirmed.";
                }
            }
            catch (Exception ex)
            {
                result.Outcome = ProcessCloseOutcome.Failed;
                result.Message = ex.Message;
            }

            return result;
        }

        private static Process? FindProcess(int pid)
        {
            try
            {
                return Process.GetProcessById(pid);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static bool IsSameProcess(Process process, string processName, DateTime? startedUtc) =>
            string.Equals(process.ProcessName, processName, StringComparison.OrdinalIgnoreCase)
            && (startedUtc == null || process.StartTime.ToUniversalTime() == startedUtc);

        private static bool WaitForExit(int pid, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    using var proc = Process.GetProcessById(pid);
                    if (proc.HasExited) return true;
                }
                catch (ArgumentException)
                {
                    return true;
                }

                Thread.Sleep(250);
            }

            return false;
        }

        private static List<IntPtr> FindWindowsForProcess(int pid)
        {
            var handles = new List<IntPtr>();
            EnumWindows((hWnd, _) =>
            {
                if (!IsWindowVisible(hWnd)) return true;
                GetWindowThreadProcessId(hWnd, out var windowPid);
                if (windowPid == (uint)pid) handles.Add(hWnd);
                return true;
            }, IntPtr.Zero);
            return handles;
        }
    }
}
