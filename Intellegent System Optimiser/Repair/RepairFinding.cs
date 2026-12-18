using System;

namespace IntellegentSystemOptimiser.Repair
{
    public class RepairFinding
    {
        public RepairFindingCategory Category { get; set; }

        public string? FilePath { get; set; }

        public string Message { get; set; } = string.Empty;

        public DateTimeOffset LoggedAt { get; set; }
    }
}