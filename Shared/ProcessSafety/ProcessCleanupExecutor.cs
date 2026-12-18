using System;
using System.Collections.Generic;
using UtilitySuite.Shared.ProcessSafety.Models;

namespace UtilitySuite.Shared.ProcessSafety
{
    // Re-validates each sample (defense in depth - never trust a decision computed earlier in the workflow
    // without the data to back it up still in hand) and, for anything not blocked, defers the actual close
    // mechanics to GracefulProcessTerminator rather than re-implementing WM_CLOSE/TerminateProcess here.
    public class ProcessCleanupExecutor : IProcessCleanupExecutor
    {
        private readonly IProcessSafetyValidator _validator;
        private readonly TimeSpan _gracefulCloseTimeout;

        public ProcessCleanupExecutor(IProcessSafetyValidator validator, TimeSpan? gracefulCloseTimeout = null)
        {
            _validator = validator;
            _gracefulCloseTimeout = gracefulCloseTimeout ?? TimeSpan.FromSeconds(5);
        }

        public ProcessReport Execute(IEnumerable<ProcessSample> samples, bool allowForceKill)
        {
            var report = new ProcessReport();

            foreach (var sample in samples)
            {
                var result = new ProcessActionResult { Pid = sample.Pid, ProcessName = sample.ProcessName };

                try
                {
                    result.SafetyDecision = _validator.Validate(sample);

                    if (result.SafetyDecision == ProcessSafetyDecision.BlockedCoreSystem
                        || result.SafetyDecision == ProcessSafetyDecision.BlockedIoWait)
                    {
                        result.ActionTaken = ProcessActionTaken.None;
                        result.Message = $"Skipped: {result.SafetyDecision}";
                        report.Items.Add(result);
                        continue;
                    }

                    var closeResult = GracefulProcessTerminator.Close(sample.Pid, sample.ProcessName, allowForceKill, _gracefulCloseTimeout, sample.StartedUtc);
                    result.ActionTaken = closeResult.Outcome switch
                    {
                        ProcessCloseOutcome.ClosedGracefully => ProcessActionTaken.ClosedGracefully,
                        ProcessCloseOutcome.ForceKilled => ProcessActionTaken.Killed,
                        ProcessCloseOutcome.Failed => ProcessActionTaken.Failed,
                        _ => ProcessActionTaken.None
                    };
                    result.Message = closeResult.Message;
                }
                catch (Exception ex)
                {
                    result.ActionTaken = ProcessActionTaken.Failed;
                    result.Error = ex;
                    result.Message = ex.Message;
                }

                report.Items.Add(result);
            }

            return report;
        }
    }
}
