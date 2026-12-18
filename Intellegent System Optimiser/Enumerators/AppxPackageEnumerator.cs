using System;
using System.Collections.Generic;
using System.Linq;
using UtilitySuite.Shared.Common;

namespace IntellegentSystemOptimiser.Enumerators
{
    public class AppxPackageInfo
    {
        public string Name { get; set; } = string.Empty;
        public string PackageFullName { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        // Windows itself marks this package as required, or it's a building block other apps need.
        public bool IsSystemComponent { get; set; }

        public bool IsProvisioned { get; set; }
        public string? ProvisionedPackageName { get; set; }
    }

    public static class AppxPackageEnumerator
    {
        public static List<AppxPackageInfo> ListInstalledPackages()
        {
            var results = new Dictionary<string, AppxPackageInfo>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", "Get-AppxPackage | Select-Object Name,PackageFullName,Publisher,NonRemovable,IsFramework,SignatureKind | ConvertTo-Csv -NoTypeInformation" },
                    timeoutMs: 20000);

                if (exitCode == 0)
                {
                    foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
                    {
                        if (row.Length < 6 || string.IsNullOrWhiteSpace(row[0])) continue;
                        results[row[0]] = new AppxPackageInfo
                        {
                            Name = row[0],
                            PackageFullName = row[1],
                            Publisher = row[2],
                            IsSystemComponent = row[3] != "False" || row[4] != "False" || row[5] == "System"
                        };
                    }
                }

                var (provExitCode, provStdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", "Get-AppxProvisionedPackage -Online | Select-Object DisplayName,PackageName | ConvertTo-Csv -NoTypeInformation" },
                    timeoutMs: 20000);

                if (provExitCode == 0)
                {
                    foreach (var row in CsvUtil.Parse(provStdOut).Skip(1))
                    {
                        if (row.Length < 2 || string.IsNullOrWhiteSpace(row[1])) continue;

                        var packageName = row[1];
                        // Provisioned package names look like "<Name>_<version>_neutral__<publisherId>" - the app
                        // name is the first underscore-delimited segment, which is what Get-AppxPackage calls "Name".
                        var shortName = packageName.Split('_')[0];
                        var displayName = row[0];
                        var key = results.ContainsKey(shortName) ? shortName
                            : results.ContainsKey(displayName) ? displayName
                            : shortName;

                        if (results.TryGetValue(key, out var existing))
                        {
                            existing.IsProvisioned = true;
                            existing.ProvisionedPackageName = packageName;
                        }
                        else
                        {
                            results[key] = new AppxPackageInfo
                            {
                                Name = key,
                                IsProvisioned = true,
                                ProvisionedPackageName = packageName
                            };
                        }
                    }
                }
            }
            catch
            {
                // ignore - PowerShell unavailable or Appx cmdlets not present
            }

            return results.Values.OrderBy(p => p.Name).ToList();
        }
    }
}
