using System.Collections.Generic;

namespace UtilitySuite.DriverHealthMonitor.UpdateCheck.Models
{
    public class DriverUpdateSearchResult
    {
        public bool Success { get; set; }

        // Set when !Success (Windows Update service unreachable, no network, search failed) so the caller
        // can show a clear, actionable reason instead of just "0 updates found".
        public string? Message { get; set; }

        public List<DriverUpdateCandidate> Updates { get; set; } = new();
    }
}
