using System.Collections.Generic;
using UtilitySuite.Shared.ProcessSafety.Models;

namespace UtilitySuite.Shared.ProcessSafety
{
    public interface IProcessCleanupExecutor
    {
        ProcessReport Execute(IEnumerable<ProcessSample> samples, bool allowForceKill);
    }
}
