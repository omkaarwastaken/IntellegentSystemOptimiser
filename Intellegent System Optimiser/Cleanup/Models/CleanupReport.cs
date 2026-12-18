using System.Collections.Generic;
using System.Linq;

namespace IntellegentSystemOptimiser.Cleanup.Models
{
    public class CleanupReport
    {
        public List<CleanupItemResult> Items { get; set; } = new List<CleanupItemResult>();

        public int DeletedCount => Items.Count(i => i.Disposition == CleanupDisposition.Deleted);

        public int RecycledCount => Items.Count(i => i.Disposition == CleanupDisposition.Recycled);

        public int SkippedCount => Items.Count(i => i.Disposition == CleanupDisposition.Skipped);

        public int FailedCount => Items.Count(i => i.Disposition == CleanupDisposition.Failed);

        // Files in the Recycle Bin still take up space, so they aren't counted as freed.
        public long BytesFreed => Items.Where(i => i.Disposition == CleanupDisposition.Deleted).Sum(i => i.Size);

        public long BytesRecycled => Items.Where(i => i.Disposition == CleanupDisposition.Recycled).Sum(i => i.Size);
    }
}