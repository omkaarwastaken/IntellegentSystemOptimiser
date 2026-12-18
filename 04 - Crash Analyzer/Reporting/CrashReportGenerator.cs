using System.Linq;
using System.Text;
using UtilitySuite.CrashAnalyzer.EventLogs;
using UtilitySuite.CrashAnalyzer.Ingestion;
using UtilitySuite.CrashAnalyzer.Reliability;
using UtilitySuite.CrashAnalyzer.Reporting.Models;

namespace UtilitySuite.CrashAnalyzer.Reporting
{
    // Mirrors the report structure of established tools like WhoCrashed/BlueScreenView: ingest dump -> resolve
    // faulting module -> template a plain-English cause, rather than surfacing raw hex to the user.
    public class CrashReportGenerator
    {
        private readonly IMinidumpAnalyzer _minidumpAnalyzer;
        private readonly IEventLogCorrelator _eventLogCorrelator;
        private readonly IReliabilityHistoryReader _reliabilityHistoryReader;

        public CrashReportGenerator(
            IMinidumpAnalyzer minidumpAnalyzer,
            IEventLogCorrelator eventLogCorrelator,
            IReliabilityHistoryReader reliabilityHistoryReader)
        {
            _minidumpAnalyzer = minidumpAnalyzer;
            _eventLogCorrelator = eventLogCorrelator;
            _reliabilityHistoryReader = reliabilityHistoryReader;
        }

        public CrashReport Generate(string dumpPath)
        {
            var dump = _minidumpAnalyzer.Analyze(dumpPath);
            var report = new CrashReport { Dump = dump };

            var sb = new StringBuilder();

            if (!dump.AnalyzerAvailable)
            {
                sb.AppendLine(dump.Message);
                report.PlainEnglishSummary = sb.ToString();
                return report;
            }

            // A bug check code only ever appears in a kernel (BSOD) dump. An application crash dump
            // (the far more common case - any unhandled exception WER captures) has no bug check at
            // all; cdb's !analyze -v gives a faulting module/bucket ID instead. Both are "a crash we
            // can explain", so both get a plain-English summary plus correlation/reliability lookups,
            // not just the kernel case.
            if (dump.BugCheckCode.HasValue)
            {
                var entry = BugCheckCatalog.Describe(dump.BugCheckCode.Value);
                sb.AppendLine($"What happened: {entry.Description} (0x{dump.BugCheckCode.Value:X8}).");
                if (dump.FaultingModule != null)
                {
                    sb.AppendLine($"Likely cause: {dump.FaultingModule}.");
                }
                sb.AppendLine($"Suggested next step: {entry.RecommendedAction}");
            }
            else if (dump.FaultingModule != null || dump.BucketId != null)
            {
                sb.AppendLine("What happened: an application crashed (unhandled exception), not a system bug check.");
                if (dump.FaultingModule != null)
                {
                    sb.AppendLine($"Likely cause: {dump.FaultingModule}.");
                }
                if (dump.BucketId != null)
                {
                    sb.AppendLine($"Failure bucket: {dump.BucketId}.");
                }
                sb.AppendLine("Suggested next step: check for an update to the faulting module above, or reinstall/repair the application if it's third-party.");
            }
            else
            {
                sb.AppendLine("Dump was analyzed, but no bug check code or faulting module could be extracted from cdb's output.");
                sb.AppendLine("Raw !analyze -v output is available in Dump.RawAnalysis for manual review.");
                report.PlainEnglishSummary = sb.ToString();
                return report;
            }

            var events = _eventLogCorrelator.FindNear(System.IO.File.GetLastWriteTimeUtc(dumpPath));
            report.CorrelatedEvents = events;
            if (events.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Related Event Viewer entries around the same time:");
                foreach (var evt in events.Take(5))
                {
                    sb.AppendLine($"  [{evt.LogName} #{evt.EventId}] {evt.TimeCreatedUtc:u}");
                }
            }

            var reliability = _reliabilityHistoryReader.ReadRecent();
            report.RecentReliabilityHistory = reliability;
            if (reliability.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"{reliability.Count} other reliability event(s) in the past 7 days (see Reliability Monitor for full context).");
            }

            report.PlainEnglishSummary = sb.ToString();
            return report;
        }
    }
}
