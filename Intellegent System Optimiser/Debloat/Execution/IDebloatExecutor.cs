using System.Collections.Generic;
using IntellegentSystemOptimiser.Debloat.Models;
using IntellegentSystemOptimiser.Enumerators;

namespace IntellegentSystemOptimiser.Debloat.Execution
{
    public interface IDebloatExecutor
    {
        DebloatReport Execute(IEnumerable<AppxPackageInfo> packages);
    }
}
