using System;
using System.Collections.Generic;

namespace UtilitySuite.CrashAnalyzer.EventLogs
{
    public interface IEventLogCorrelator
    {
        // Returns WER bug-check reports (1001), unexpected shutdowns (Kernel-Power 41), and application
        // crashes (Application Error 1000) within +/- windowMinutes of the given crash time.
        List<Models.EventLogEntrySummary> FindNear(DateTime crashTimeUtc, int windowMinutes = 5);
    }
}
