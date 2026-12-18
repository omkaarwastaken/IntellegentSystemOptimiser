using System.Collections.Generic;

namespace UtilitySuite.DriverHealthMonitor.Temperature
{
    public interface IThermalReader
    {
        List<Models.ThermalReading> ReadZones();
    }
}
