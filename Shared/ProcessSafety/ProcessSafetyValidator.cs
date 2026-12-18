using UtilitySuite.Shared.ProcessSafety.Models;

namespace UtilitySuite.Shared.ProcessSafety
{
    public class ProcessSafetyValidator : IProcessSafetyValidator
    {
        // Best-effort proxies only: .NET has no per-process thread-wait-state API without kernel-level P/Invoke
        // (NtQuerySystemInformation). A process with negligible CPU and no working-set growth across the sampling
        // window is treated as idle; anything with recent CPU activity or memory growth is treated as doing real
        // work and left alone (a substitute for true I/O-wait detection).
        private const double IdleCpuPercentThreshold = 1.0;
        private const long IdleWorkingSetGrowthBytesThreshold = 5 * 1024 * 1024;
        private const int HighHandleCountThreshold = 300;

        public ProcessSafetyDecision Validate(ProcessSample sample)
        {
            // Anything that belongs to Windows, security software or hardware - or that we can't identify at
            // all - is blocked. "Don't know" is never treated as "safe".
            if (sample.Pid <= 4
                || CoreSystemProcessNames.Names.Contains(sample.ProcessName)
                || ProtectedSoftware.ClassifyRunning(sample.ExecutablePath) != ProtectionReason.None)
            {
                return ProcessSafetyDecision.BlockedCoreSystem;
            }

            var looksActive = sample.AverageCpuPercent > IdleCpuPercentThreshold
                || sample.WorkingSetDeltaBytes > IdleWorkingSetGrowthBytesThreshold;
            if (looksActive)
            {
                return ProcessSafetyDecision.BlockedIoWait;
            }

            if (sample.HasChildren)
            {
                return ProcessSafetyDecision.WarnHasChildren;
            }

            if (sample.HandleCount > HighHandleCountThreshold)
            {
                return ProcessSafetyDecision.WarnOpenHandles;
            }

            return ProcessSafetyDecision.SafeToClose;
        }
    }
}
