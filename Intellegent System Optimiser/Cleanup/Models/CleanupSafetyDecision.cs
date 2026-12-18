namespace IntellegentSystemOptimiser.Cleanup.Models
{
    public enum CleanupSafetyDecision
    {
        Approved,
        BlockedProtectedPath,
        BlockedReparsePoint,
        BlockedOutsideScope,
        BlockedMissing,
        BlockedOpenHandle,
        BlockedInvalidTarget
    }
}