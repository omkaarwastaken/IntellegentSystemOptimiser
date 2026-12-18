using UtilitySuite.DriverHealthMonitor.UpdateCheck.Models;

namespace UtilitySuite.DriverHealthMonitor.UpdateCheck
{
    public interface IWindowsUpdateDriverChecker
    {
        // Read-only: only ever searches. Never calls Download()/Install() on anything it finds.
        DriverUpdateSearchResult SearchAvailableDriverUpdates();
    }
}
