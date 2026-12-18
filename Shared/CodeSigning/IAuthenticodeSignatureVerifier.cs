namespace UtilitySuite.Shared.CodeSigning
{
    public class SignatureCheckResult
    {
        public bool IsSigned { get; set; }
        public bool IsTrusted { get; set; }
        public string? SignerName { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public interface IAuthenticodeSignatureVerifier
    {
        // Read-only, offline check - never modifies anything. Uses the same WinVerifyTrust call Windows itself
        // uses for Authenticode/SmartScreen decisions, so results match what File Properties > Digital
        // Signatures shows. Shared because both Background Process Intelligence (is this exe trustworthy?) and
        // Driver Health Monitor (is this driver WHQL/properly signed?) need the same underlying check.
        SignatureCheckResult Verify(string filePath);
    }
}
