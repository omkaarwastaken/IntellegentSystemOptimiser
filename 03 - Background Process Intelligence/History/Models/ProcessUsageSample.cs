using System;

namespace UtilitySuite.BackgroundProcessIntelligence.History.Models
{
    public class ProcessUsageSample
    {
        public DateTime TimestampUtc { get; set; }
        public float CpuPercent { get; set; }
        public long WorkingSetBytes { get; set; }
    }
}
