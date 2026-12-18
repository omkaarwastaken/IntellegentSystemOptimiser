using System.Collections.Generic;
using UtilitySuite.CrashAnalyzer.EventLogs.Models;
using UtilitySuite.CrashAnalyzer.Ingestion.Models;
using UtilitySuite.CrashAnalyzer.Reliability.Models;

namespace UtilitySuite.CrashAnalyzer.Reporting.Models
{
    public class CrashReport
    {
        public MinidumpSummary Dump { get; set; } = new();
        public List<EventLogEntrySummary> CorrelatedEvents { get; set; } = new();
        public List<ReliabilityRecord> RecentReliabilityHistory { get; set; } = new();
        public string PlainEnglishSummary { get; set; } = string.Empty;
    }
}
