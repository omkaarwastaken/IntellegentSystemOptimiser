using System.Collections.Generic;

namespace UtilitySuite.DriverHealthMonitor.DiskHealth
{
    public interface IDiskFailurePredictor
    {
        List<Models.DiskHealthStatus> CheckAll();
    }
}
