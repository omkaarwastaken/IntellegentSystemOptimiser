using UtilitySuite.BackgroundProcessIntelligence.Enumeration.Models;
using UtilitySuite.BackgroundProcessIntelligence.Reputation.Models;
using UtilitySuite.Shared;
using UtilitySuite.Shared.CodeSigning;

namespace UtilitySuite.BackgroundProcessIntelligence.Reputation
{
    // Offline-only composite: Authenticode signature (cheap, reliable, no network) + a path heuristic
    // (unsigned + running from %TEMP%/%AppData% is a well-established red flag). Deliberately does NOT call
    // out to VirusTotal here - see VirusTotalHashReputationProvider for that, kept as a separate, explicitly
    // opt-in step so this default path never makes a network call.
    public class HeuristicReputationScorer : IReputationScorer
    {
        private readonly IAuthenticodeSignatureVerifier _signatureVerifier;

        public HeuristicReputationScorer(IAuthenticodeSignatureVerifier signatureVerifier)
        {
            _signatureVerifier = signatureVerifier;
        }

        public ReputationResult Score(ProcessInfo process)
        {
            if (string.IsNullOrWhiteSpace(process.ExecutablePath))
            {
                return new ReputationResult
                {
                    Tier = ReputationTier.Unknown,
                    Explanation = "No executable path available (often a protected system process)."
                };
            }

            var signature = _signatureVerifier.Verify(process.ExecutablePath);
            var runningFromUserWritable = LooksUserWritable(process.ExecutablePath);

            var tier = (signature.IsTrusted, runningFromUserWritable) switch
            {
                (true, false) => ReputationTier.Trusted,
                (true, true) => ReputationTier.Caution,
                (false, true) => ReputationTier.HighSuspicion,
                (false, false) => ReputationTier.Caution
            };

            return new ReputationResult
            {
                Tier = tier,
                IsSigned = signature.IsSigned,
                IsTrustedSignature = signature.IsTrusted,
                SignerName = signature.SignerName,
                RunningFromUserWritableLocation = runningFromUserWritable,
                Explanation = BuildExplanation(signature.IsTrusted, runningFromUserWritable)
            };
        }

        private static bool LooksUserWritable(string path)
        {
            var lower = path.ToLowerInvariant();
            return lower.Contains(@"\appdata\") || lower.Contains(@"\temp\") || lower.Contains(@"\downloads\");
        }

        private static string BuildExplanation(bool trustedSignature, bool userWritable)
        {
            if (trustedSignature && !userWritable) return "Signed by a trusted publisher, running from a normal install location.";
            if (trustedSignature && userWritable) return "Signed, but running from a user-writable folder - usually fine (installers, portable apps) but worth a glance.";
            if (!trustedSignature && userWritable) return "Not signed by a trusted publisher AND running from a user-writable folder - a common malware pattern. Not a verdict; look closer before acting.";
            return "Not signed by a trusted publisher. Common for scripts/dev tools too - not a verdict on its own.";
        }
    }
}
