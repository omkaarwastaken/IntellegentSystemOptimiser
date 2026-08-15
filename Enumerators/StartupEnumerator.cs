using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace IntellegentSystemOptimiser.Enumerators
{
    public static class StartupEnumerator
    {
        public static List<string> ListStartupEntries()
        {
            var results = new List<string>();

            try
            {
                // Startup folders
                var userStartup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                var commonStartup = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);

                void scanFolder(string folder)
                {
                    if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
                    try
                    {
                        foreach (var file in Directory.EnumerateFiles(folder))
                        {
                            results.Add($"StartupFolder: {file}");
                        }
                    }
                    catch { }
                }

                scanFolder(userStartup);
                scanFolder(commonStartup);

                // Registry Run keys
                string[] runKeys = new[]
                {
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce",
                    @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Run"
                };

                foreach (var keyPath in runKeys)
                {
                    try
                    {
                        using var key = Registry.CurrentUser.OpenSubKey(keyPath);
                        if (key != null)
                        {
                            foreach (var name in key.GetValueNames())
                            {
                                try
                                {
                                    var val = key.GetValue(name)?.ToString() ?? string.Empty;
                                    results.Add($"HKCU: {name} => {val}");
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }

                    try
                    {
                        using var key = Registry.LocalMachine.OpenSubKey(keyPath);
                        if (key != null)
                        {
                            foreach (var name in key.GetValueNames())
                            {
                                try
                                {
                                    var val = key.GetValue(name)?.ToString() ?? string.Empty;
                                    results.Add($"HKLM: {name} => {val}");
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                }
            }
            catch
            {
                // ignore
            }

            return results;
        }
    }
}
