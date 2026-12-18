using System.Collections.Generic;
using System.Linq;
using UtilitySuite.Shared.Common;

namespace IntellegentSystemOptimiser.Enumerators
{
    public class ScheduledTaskInfo
    {
        public string TaskName { get; set; } = string.Empty;
        public string TaskPath { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;

        public string FullPath => TaskPath.EndsWith("\\") ? TaskPath + TaskName : TaskPath + "\\" + TaskName;
    }

    public static class ScheduledTaskEnumerator
    {
        // Task Manager's Startup tab only reads Run keys and the Startup folder - it never shows Scheduled Tasks,
        // even ones with a Boot/Logon trigger. This is the source that fills that gap.
        public static List<ScheduledTaskInfo> ListBootOrLogonTasks()
        {
            var results = new List<ScheduledTaskInfo>();

            try
            {
                const string script =
                    "Get-ScheduledTask | Where-Object { $_.Triggers | Where-Object { $_.CimClass.CimClassName -match 'Boot|Logon' } } " +
                    "| Select-Object TaskName,TaskPath,State | ConvertTo-Csv -NoTypeInformation";

                var (exitCode, stdOut, _) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: 20000);

                if (exitCode == 0)
                {
                    foreach (var row in CsvUtil.Parse(stdOut).Skip(1))
                    {
                        if (row.Length < 3 || string.IsNullOrWhiteSpace(row[0])) continue;
                        results.Add(new ScheduledTaskInfo { TaskName = row[0], TaskPath = row[1], State = row[2] });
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
