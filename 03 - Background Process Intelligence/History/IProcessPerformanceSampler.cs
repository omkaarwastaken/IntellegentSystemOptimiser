using System.Collections.Generic;

namespace UtilitySuite.BackgroundProcessIntelligence.History
{
    public interface IProcessPerformanceSampler
    {
        // Samples CPU% and working set for a process name at the given interval, for the given duration.
        List<Models.ProcessUsageSample> Sample(string processName, int intervalSeconds, int durationSeconds);
    }
}
