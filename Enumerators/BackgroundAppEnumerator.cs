using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace IntellegentSystemOptimiser.Enumerators
{
    public static class BackgroundAppEnumerator
    {
        // Lists running processes that likely run in background (no main window) and are not clearly system processes
        public static List<string> ListBackgroundApps()
        {
            var results = new List<string>();
            try
            {
                var processes = Process.GetProcesses();
                var systemNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "idle",
                    "system",
                    "svchost",
                    "lsass",
                    "wininit",
                    "csrss",
                    "services",
                    "smss"
                };

                foreach (var p in processes)
                {
                    try
                    {
                        if (p.MainWindowHandle != IntPtr.Zero) continue; // has UI
                        var name = p.ProcessName;
                        if (systemNames.Contains(name)) continue;

                        string entry;
                        try
                        {
                            var path = p.MainModule?.FileName;
                            entry = path != null ? $"{name} (PID {p.Id}) - {path}" : $"{name} (PID {p.Id})";
                        }
                        catch
                        {
                            entry = $"{name} (PID {p.Id})";
                        }

                        results.Add(entry);
                    }
                    catch
                    {
                        // ignore process access errors
                    }
                }

                results = results.Distinct().OrderBy(r => r).ToList();
            }
            catch
            {
                // ignore
            }

            return results;
        }
    }
}
