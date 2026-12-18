using System;

namespace UtilitySuite.Shared.ProcessSafety.Models
{
    public class ProcessActionResult
    {
        public int Pid { get; set; }

        public string ProcessName { get; set; } = string.Empty;

        public ProcessSafetyDecision SafetyDecision { get; set; }

        public ProcessActionTaken ActionTaken { get; set; }

        public string Message { get; set; } = string.Empty;

        public Exception? Error { get; set; }
    }
}
