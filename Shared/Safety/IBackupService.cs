namespace UtilitySuite.Shared.Safety
{
    public interface IBackupService
    {
        // Writes a JSON snapshot of an item before it is disabled/removed/changed. Returns the backup file path.
        // Same pattern as IntellegentSystemOptimiser.Safety.IBackupService - generalized here so every new
        // component gets the same "snapshot before you touch anything" guarantee for free.
        string Record(string component, string key, object payload);
    }
}
