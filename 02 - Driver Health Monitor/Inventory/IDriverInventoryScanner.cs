using System.Collections.Generic;

namespace UtilitySuite.DriverHealthMonitor.Inventory
{
    public interface IDriverInventoryScanner
    {
        List<Models.DriverInfo> ScanInstalledDrivers();
    }
}
