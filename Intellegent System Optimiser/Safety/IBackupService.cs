namespace IntellegentSystemOptimiser.Safety
{
    public interface IBackupService
    {
        // Writes a JSON snapshot of an item before it is disabled/removed. Returns the backup file path.
        string Record(string component, string key, object payload);
    }
}
