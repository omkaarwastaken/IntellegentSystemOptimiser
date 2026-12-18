using System.Collections.Generic;
using System.Linq;
using UtilitySuite.Shared.Common;

namespace IntellegentSystemOptimiser.Enumerators
{
    public class ServiceInfo
    {
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string StartMode { get; set; } = string.Empty;
    }

    public static class ServiceEnumerator
    {
        // Only auto-starting services are worth flagging - manual/disabled ones don't affect boot/logon time.
        public static List<ServiceInfo> ListAutoStartServices()
        {
            var results = new List<ServiceInfo>();

            try
            {
                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[]
                    {
                        "-NoProfile", "-Command",
                        "Get-CimInstance Win32_Service | Where-Object { $_.StartMode -eq 'Auto' } | Select-Object Name,DisplayName,StartMode | ConvertTo-Csv -NoTypeInformation"
                    },
                    timeoutMs: 20000);

                if (exitCode == 0)
                {
                    foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
                    {
                        if (row.Length < 3 || string.IsNullOrWhiteSpace(row[0])) continue;
                        results.Add(new ServiceInfo { Name = row[0], DisplayName = row[1], StartMode = row[2] });
                    }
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
