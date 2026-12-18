using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace UtilitySuite.Shared.ProcessSafety
{
    // Finds every program that currently has a window the user could be looking at (including minimised ones).
    //
    // Process.MainWindowHandle isn't enough on its own: Microsoft Store apps draw inside a frame that belongs
    // to a different process, so an open Calculator would look like it had no window at all.
    public static class OpenWindows
    {
        private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextLength(IntPtr window);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder name, int maxLength);

        public static HashSet<int> GetProcessIds()
        {
            var processIds = new HashSet<int>();

            EnumWindows((window, _) =>
            {
                if (!IsWindowVisible(window) || GetWindowTextLength(window) == 0) return true;

                Add(window);

                var className = new StringBuilder(64);
                GetClassName(window, className, className.Capacity);
                if (className.ToString() == "ApplicationFrameWindow")
                {
                    EnumChildWindows(window, (child, _) => { Add(child); return true; }, IntPtr.Zero);
                }

                return true;
            }, IntPtr.Zero);

            return processIds;

            void Add(IntPtr window)
            {
                GetWindowThreadProcessId(window, out var processId);
                processIds.Add((int)processId);
            }
        }
    }
}