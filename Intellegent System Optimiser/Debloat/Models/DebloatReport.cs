using System.Collections.Generic;
using System.Linq;

namespace IntellegentSystemOptimiser.Debloat.Models
{
    public class DebloatReport
    {
        public List<DebloatItemResult> Items { get; set; } = new List<DebloatItemResult>();

        public int RemovedCount => Items.Count(i => i.Disposition == DebloatDisposition.Removed);

        public int SkippedCount => Items.Count(i => i.Disposition == DebloatDisposition.Skipped);

        public int FailedCount => Items.Count(i => i.Disposition == DebloatDisposition.Failed);
    }
}
