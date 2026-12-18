using System;

namespace IntellegentSystemOptimiser.Startup.Models
{
    public class StartupItemResult
    {
        public StartupSource Source { get; set; }

        public string Identifier { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        public StartupSafetyDecision SafetyDecision { get; set; }

        public StartupDisposition Disposition { get; set; }

        public bool BackedUp { get; set; }

        public string Message { get; set; } = string.Empty;

        public Exception? Error { get; set; }
    }
}
