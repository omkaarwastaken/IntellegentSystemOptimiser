using UtilitySuite.Shared;

namespace UtilitySuite.BackgroundProcessIntelligence.Reputation.Models
{
    public class ReputationResult
    {
        public ReputationTier Tier { get; set; } = ReputationTier.Unknown;
        public bool IsSigned { get; set; }
        public bool IsTrustedSignature { get; set; }
        public string? SignerName { get; set; }
        public bool RunningFromUserWritableLocation { get; set; }
        public string Explanation { get; set; } = string.Empty;
    }
}
