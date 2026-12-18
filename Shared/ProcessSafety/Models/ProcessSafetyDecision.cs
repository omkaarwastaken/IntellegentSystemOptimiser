namespace UtilitySuite.Shared.ProcessSafety.Models
{
    public enum ProcessSafetyDecision
    {
        SafeToClose,
        WarnHasChildren,
        WarnOpenHandles,
        BlockedCoreSystem,
        BlockedIoWait
    }
}
