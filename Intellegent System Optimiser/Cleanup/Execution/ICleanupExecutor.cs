using System.Collections.Generic;
using IntellegentSystemOptimiser.Cleanup.Models;

namespace IntellegentSystemOptimiser.Cleanup.Execution
{
    public interface ICleanupExecutor
    {
        CleanupReport Execute(IEnumerable<string> paths);
    }
}