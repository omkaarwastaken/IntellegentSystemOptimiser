using System;
using UtilitySuite.Shared.Common;

namespace IntellegentSystemOptimiser.Safety
{
    public class RestorePointService : IRestorePointService
    {
        public bool TryCreateRestorePoint(string description)
        {
            try
            {
                var escapedDescription = description.Replace("'", "''");
                var script = $"Checkpoint-Computer -Description '{escapedDescription}' -RestorePointType 'MODIFY_SETTINGS'";

                var (exitCode, _, stdErr) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: 60000);

                if (exitCode != 0)
                {
                    Console.WriteLine($"Warning: could not create a restore point ({stdErr.Trim()}). Continuing without one.");
                    return false;
                }

                Console.WriteLine("Restore point created.");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Warning: could not create a restore point ({ex.Message}). Continuing without one.");
                return false;
            }
        }
    }
}
