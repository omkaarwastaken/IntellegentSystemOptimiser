using System.Collections.Generic;

namespace UtilitySuite.BackgroundProcessIntelligence.Enumeration
{
    public interface IProcessEnumerator
    {
        List<Models.ProcessInfo> ListProcesses();
    }
}
