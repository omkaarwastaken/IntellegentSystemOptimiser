using System;

namespace UtilitySuite.CrashAnalyzer.Reliability.Models
{
    public class ReliabilityRecord
    {
        public DateTime TimeGeneratedUtc { get; set; }
        public string SourceName { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }
}
