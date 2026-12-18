using System;

namespace UtilitySuite.Shared.ProcessSafety.Models
{
    public class ProcessSample
    {
        public int Pid { get; set; }

        public string ProcessName { get; set; } = string.Empty;

        public string? ExecutablePath { get; set; }

        // Windows reuses process ids. Checked again before closing, so we never close a different program that
        // happened to be given the same id in the meantime.
        public DateTime StartedUtc { get; set; }

        public double AverageCpuPercent { get; set; }

        public long WorkingSetBytes { get; set; }

        public long WorkingSetDeltaBytes { get; set; }

        public int HandleCount { get; set; }

        // True when this program has started a different program that may depend on it.
        public bool HasChildren { get; set; }

        public TimeSpan SampledOverDuration { get; set; }
    }
}
