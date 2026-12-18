using System;
using System.Collections.Generic;
using IntellegentSystemOptimiser.Safety;
using IntellegentSystemOptimiser.Startup.Models;
using IntellegentSystemOptimiser.Startup.Validation;
using UtilitySuite.Shared.Common;

namespace IntellegentSystemOptimiser.Startup.Execution
{
    public class StartupExecutor : IStartupExecutor
    {
        private readonly IStartupSafetyValidator _validator;
        private readonly IBackupService _backupService;

        public StartupExecutor(IStartupSafetyValidator validator, IBackupService backupService)
        {
            _validator = validator;
            _backupService = backupService;
        }

        public StartupReport Execute(IEnumerable<StartupCandidate> candidates)
        {
            var report = new StartupReport();

            foreach (var candidate in candidates)
            {
                var result = new StartupItemResult
                {
                    Source = candidate.Source,
                    Identifier = candidate.Identifier,
                    DisplayName = candidate.DisplayName
                };

                try
                {
                    result.SafetyDecision = _validator.Validate(candidate);
                    if (result.SafetyDecision != StartupSafetyDecision.Approved)
                    {
                        result.Disposition = StartupDisposition.Skipped;
                        result.Message = $"Skipped: {result.SafetyDecision}";
                        report.Items.Add(result);
                        continue;
                    }

                    _backupService.Record("Startup", $"{candidate.Source}_{candidate.Identifier}", candidate);
                    result.BackedUp = true;

                    switch (candidate.Source)
                    {
                        case StartupSource.RunKey:
                        case StartupSource.StartupFolder:
                            SwitchOff(candidate, result);
                            break;
                        case StartupSource.Service:
                            DisableService(candidate, result);
                            break;
                        case StartupSource.ScheduledTask:
                            DisableScheduledTask(candidate, result);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    result.Disposition = StartupDisposition.Failed;
                    result.Error = ex;
                    result.Message = ex.Message;
                }

                report.Items.Add(result);
            }

            return report;
        }

        private static void SwitchOff(StartupCandidate candidate, StartupItemResult result)
        {
            if (!StartupSwitch.IsOn(candidate))
            {
                result.Disposition = StartupDisposition.Skipped;
                result.Message = "Already turned off.";
                return;
            }

            StartupSwitch.Set(candidate, on: false);
            result.Disposition = StartupDisposition.Disabled;
            result.Message = "Turned off. It can be turned back on here, in Task Manager or in Windows Settings.";
        }
        private static void DisableService(StartupCandidate candidate, StartupItemResult result)
        {
            var (exitCode, _, stdErr) = ProcessRunner.Run(
                "sc.exe",
                new[] { "config", candidate.Identifier, "start=", "demand" },
                timeoutMs: 15000);

            if (exitCode == 0)
            {
                result.Disposition = StartupDisposition.Disabled;
                result.Message = "Service start type set to Manual (backed up first).";
            }
            else
            {
                result.Disposition = StartupDisposition.Failed;
                result.Message = stdErr;
            }
        }

        private static void DisableScheduledTask(StartupCandidate candidate, StartupItemResult result)
        {
            var (exitCode, _, stdErr) = ProcessRunner.Run(
                "schtasks.exe",
                new[] { "/Change", "/TN", candidate.Identifier, "/Disable" },
                timeoutMs: 15000);

            if (exitCode == 0)
            {
                result.Disposition = StartupDisposition.Disabled;
                result.Message = "Scheduled task disabled (backed up first).";
            }
            else
            {
                result.Disposition = StartupDisposition.Failed;
                result.Message = stdErr;
            }
        }
    }
}
