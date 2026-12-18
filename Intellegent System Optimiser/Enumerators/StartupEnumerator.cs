using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IntellegentSystemOptimiser.Startup.Execution;
using IntellegentSystemOptimiser.Startup.Models;
using IntellegentSystemOptimiser.Startup.Validation;
using Microsoft.Win32;

namespace IntellegentSystemOptimiser.Enumerators
{
    public static class StartupEnumerator
    {
        // RunOnce is left out on purpose. Those entries are the final step of an installation or a Windows
        // update, run a single time and then removed; blocking one can leave software half-installed.
        private static readonly string[] RunKeys =
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Run"
        };

        public static List<StartupCandidate> ListStartupCandidates()
        {
            var results = new List<StartupCandidate>();

            AddFolder(results, Environment.SpecialFolder.Startup, "HKCU");
            AddFolder(results, Environment.SpecialFolder.CommonStartup, "HKLM");

            foreach (var keyPath in RunKeys)
            {
                AddRunKey(results, Registry.CurrentUser, "HKCU", keyPath);
                AddRunKey(results, Registry.LocalMachine, "HKLM", keyPath);
            }

            return results;
        }

        public static List<string> ListStartupEntries() => ListStartupCandidates()
            .Select(c => $"{c.DisplayName} => {c.CommandOrTarget}{(c.IsEnabled ? "" : " (turned off)")}")
            .ToList();

        private static void AddFolder(List<StartupCandidate> results, Environment.SpecialFolder specialFolder, string hiveLabel)
        {
            try
            {
                var folder = Environment.GetFolderPath(specialFolder);
                if (!Directory.Exists(folder)) return;

                foreach (var file in Directory.EnumerateFiles(folder))
                {
                    // A hidden Windows file that only stores the folder's icon. It's never launched.
                    if (string.Equals(Path.GetFileName(file), "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                    Add(results, new StartupCandidate
                    {
                        Source = StartupSource.StartupFolder,
                        Identifier = file,
                        DisplayName = Path.GetFileNameWithoutExtension(file),
                        RegistryHive = hiveLabel,
                        CommandOrTarget = file,
                        ProgramPath = StartupTarget.FromStartupFolderItem(file)
                    });
                }
            }
            catch
            {
                // Not allowed to read this folder.
            }
        }

        private static void AddRunKey(List<StartupCandidate> results, RegistryKey hive, string hiveLabel, string keyPath)
        {
            try
            {
                using var key = hive.OpenSubKey(keyPath);
                if (key == null) return;

                foreach (var name in key.GetValueNames())
                {
                    var command = key.GetValue(name)?.ToString();
                    if (string.IsNullOrEmpty(name) || string.IsNullOrWhiteSpace(command)) continue;

                    Add(results, new StartupCandidate
                    {
                        Source = StartupSource.RunKey,
                        Identifier = name,
                        DisplayName = name,
                        RegistryHive = hiveLabel,
                        RegistryKeyPath = keyPath,
                        CommandOrTarget = command,
                        ProgramPath = StartupTarget.FromCommand(command)
                    });
                }
            }
            catch
            {
                // Not allowed to read this key.
            }
        }

        private static void Add(List<StartupCandidate> results, StartupCandidate candidate)
        {
            candidate.IsEnabled = StartupSwitch.IsOn(candidate);
            results.Add(candidate);
        }
    }
}