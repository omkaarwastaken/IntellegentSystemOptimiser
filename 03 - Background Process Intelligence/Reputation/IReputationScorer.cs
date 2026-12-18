using UtilitySuite.BackgroundProcessIntelligence.Enumeration.Models;

namespace UtilitySuite.BackgroundProcessIntelligence.Reputation
{
    public interface IReputationScorer
    {
        // Always produces a tier, never a verdict - see research doc: "never claim certainty".
        Models.ReputationResult Score(ProcessInfo process);
    }
}
