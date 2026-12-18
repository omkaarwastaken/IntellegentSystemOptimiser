using System;

namespace IntellegentSystemOptimiser.Debloat.Models
{
    public class DebloatItemResult
    {
        public string Name { get; set; } = string.Empty;

        public string PackageFullName { get; set; } = string.Empty;

        public DebloatSafetyDecision SafetyDecision { get; set; }

        public DebloatDisposition Disposition { get; set; }

        public string Message { get; set; } = string.Empty;

        public Exception? Error { get; set; }
    }
}
