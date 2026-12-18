namespace UtilitySuite.CrashAnalyzer.Ingestion
{
    public interface IMinidumpAnalyzer
    {
        Models.MinidumpSummary Analyze(string dumpPath);
    }
}
