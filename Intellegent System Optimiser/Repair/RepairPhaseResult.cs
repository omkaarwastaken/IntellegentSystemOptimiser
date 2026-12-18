using System;
using System.Collections.Generic;

namespace IntellegentSystemOptimiser.Repair
{
    public class RepairPhaseResult
    {
        public RepairPhase Phase { get; set; }

        public string CommandLine { get; set; } = string.Empty;

        public int? ExitCode { get; set; }

        public DateTimeOffset StartedAt { get; set; }

        public DateTimeOffset EndedAt { get; set; }

        public string StandardOutput { get; set; } = string.Empty;

        public string StandardError { get; set; } = string.Empty;

        public List<RepairFinding> Findings { get; set; } = new List<RepairFinding>();

        public bool Succeeded => ExitCode.HasValue && ExitCode.Value == 0;

        public TimeSpan Duration => EndedAt - StartedAt;
    }
}