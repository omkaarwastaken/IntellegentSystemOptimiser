using System.Collections.Generic;
using System.Linq;

namespace IntellegentSystemOptimiser.Startup.Models
{
    public class StartupReport
    {
        public List<StartupItemResult> Items { get; set; } = new List<StartupItemResult>();

        public int DisabledCount => Items.Count(i => i.Disposition == StartupDisposition.Disabled);

        public int SkippedCount => Items.Count(i => i.Disposition == StartupDisposition.Skipped);

        public int FailedCount => Items.Count(i => i.Disposition == StartupDisposition.Failed);
    }
}
