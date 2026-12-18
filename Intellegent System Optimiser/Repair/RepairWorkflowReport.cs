using System.Collections.Generic;
using System.Linq;

namespace IntellegentSystemOptimiser.Repair
{
    public class RepairWorkflowReport
    {
        public List<RepairPhaseResult> Phases { get; set; } = new List<RepairPhaseResult>();

        public bool RequiresElevation { get; set; }

        public bool IsSuccessful => Phases.Count > 0 && Phases.All(p => p.Succeeded);

        public IEnumerable<RepairFinding> AllFindings => Phases.SelectMany(p => p.Findings);
    }
}