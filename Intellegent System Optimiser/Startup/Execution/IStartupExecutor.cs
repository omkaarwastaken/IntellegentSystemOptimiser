using System.Collections.Generic;
using IntellegentSystemOptimiser.Startup.Models;

namespace IntellegentSystemOptimiser.Startup.Execution
{
    public interface IStartupExecutor
    {
        StartupReport Execute(IEnumerable<StartupCandidate> candidates);
    }
}
