using System;

namespace IntellegentSystemOptimiser.Cleanup.Models
{
    public class CleanupItemResult
    {
        public string Path { get; set; } = string.Empty;

        public CleanupSafetyDecision SafetyDecision { get; set; }

        public CleanupDisposition Disposition { get; set; }

        // Bytes freed by this item - only meaningful when Disposition is Deleted (captured right
        // before the delete, not from stale discovery-time data). Always 0 for directories, since
        // they're only ever deleted once confirmed empty.
        public long Size { get; set; }

        public string Message { get; set; } = string.Empty;

        public Exception? Error { get; set; }
    }
}