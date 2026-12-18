using System;
using System.Collections.Generic;

namespace IntellegentSystemOptimiser.Repair
{
    public interface ICbsLogParser
    {
        IReadOnlyList<RepairFinding> ParseFindings(DateTimeOffset since, string? logPath = null);
    }
}