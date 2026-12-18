using System.Collections.Generic;
using System.Diagnostics;

namespace UtilitySuite.Shared.Common
{
    // Shared across all components: run an external tool (powershell.exe, pnputil.exe, cdb.exe, dism.exe, ...)
    // with a timeout, capturing stdout/stderr instead of letting a window pop up or a hang block the caller.
    public static class ProcessRunner
    {
        public static (int ExitCode, string StdOut, string StdErr) Run(string fileName, IEnumerable<string> arguments, int timeoutMs = 15000)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = SystemTools.Resolve(fileName),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = new Process { StartInfo = startInfo };

            if (!process.Start())
            {
                return (-1, string.Empty, "Failed to start process.");
            }

            var stdOutTask = process.StandardOutput.ReadToEndAsync();
            var stdErrTask = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(timeoutMs))
            {
                try { process.Kill(true); } catch { }
                return (-1, string.Empty, "Process timed out.");
            }

            return (process.ExitCode, stdOutTask.Result, stdErrTask.Result);
        }
    }
}
