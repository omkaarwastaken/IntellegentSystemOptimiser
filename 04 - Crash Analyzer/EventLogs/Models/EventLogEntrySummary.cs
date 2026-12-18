using System;

namespace UtilitySuite.CrashAnalyzer.EventLogs.Models
{
    public class EventLogEntrySummary
    {
        public string LogName { get; set; } = string.Empty;
        public int EventId { get; set; }
        public DateTime TimeCreatedUtc { get; set; }
        public string? Message { get; set; }
    }
}
