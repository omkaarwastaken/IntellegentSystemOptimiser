using System.Collections.Generic;
using System.Linq;
using UtilitySuite.BackgroundProcessIntelligence.Enumeration.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.BackgroundProcessIntelligence.Enumeration
{
    // Win32_Process.CommandLine is the documented, safe way to get a process's full command line - the
    // alternative (NtQuerySystemInformation/NtQueryInformationProcess) is undocumented and avoided here.
    public class WmiProcessEnumerator : IProcessEnumerator
    {
        public List<ProcessInfo> ListProcesses()
        {
            var results = new List<ProcessInfo>();

            try
            {
                const string script =
                    "Get-CimInstance Win32_Process | " +
                    "Select-Object ProcessId,ParentProcessId,Name,ExecutablePath,CommandLine | " +
                    "ConvertTo-Csv -NoTypeInformation";

                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: 30000);

                if (exitCode != 0) return results;

                foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
                {
                    if (row.Length < 5 || !int.TryParse(row[0], out var pid)) continue;

                    int.TryParse(row[1], out var parentPid);

                    results.Add(new ProcessInfo
                    {
                        Pid = pid,
                        ParentPid = parentPid,
                        Name = row[2],
                        ExecutablePath = string.IsNullOrWhiteSpace(row[3]) ? null : row[3],
                        CommandLine = string.IsNullOrWhiteSpace(row[4]) ? null : row[4]
                    });
                }
            }
            catch
            {
                // Best-effort discovery - empty list on failure rather than throwing.
            }

            return results;
        }
    }
}
