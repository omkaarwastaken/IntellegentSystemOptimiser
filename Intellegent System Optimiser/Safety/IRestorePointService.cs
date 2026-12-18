namespace IntellegentSystemOptimiser.Safety
{
    public interface IRestorePointService
    {
        // Best-effort: a failure (System Restore disabled, non-admin, 24h throttle) is reported but never blocks the caller.
        bool TryCreateRestorePoint(string description);
    }
}
