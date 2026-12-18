using System.Collections.Generic;

namespace UtilitySuite.CrashAnalyzer.Reliability
{
    public interface IReliabilityHistoryReader
    {
        List<Models.ReliabilityRecord> ReadRecent(int days = 7);
    }
}
