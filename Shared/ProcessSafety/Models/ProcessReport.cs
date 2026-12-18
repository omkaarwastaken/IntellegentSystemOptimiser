using System.Collections.Generic;
using System.Linq;

namespace UtilitySuite.Shared.ProcessSafety.Models
{
    public class ProcessReport
    {
        public List<ProcessActionResult> Items { get; set; } = new List<ProcessActionResult>();

        public int ClosedCount => Items.Count(i => i.ActionTaken == ProcessActionTaken.ClosedGracefully);

        public int KilledCount => Items.Count(i => i.ActionTaken == ProcessActionTaken.Killed);

        public int SkippedCount => Items.Count(i => i.ActionTaken == ProcessActionTaken.None);

        public int FailedCount => Items.Count(i => i.ActionTaken == ProcessActionTaken.Failed);
    }
}
