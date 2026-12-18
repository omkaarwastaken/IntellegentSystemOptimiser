namespace UtilitySuite.CrashAnalyzer.Ingestion.Models
{
    public class MinidumpSummary
    {
        public string DumpPath { get; set; } = string.Empty;
        public bool AnalyzerAvailable { get; set; }
        public uint? BugCheckCode { get; set; }
        public string? FaultingModule { get; set; }
        public string? BucketId { get; set; }
        public string RawAnalysis { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }
}
