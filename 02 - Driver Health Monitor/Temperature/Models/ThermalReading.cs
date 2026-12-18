namespace UtilitySuite.DriverHealthMonitor.Temperature.Models
{
    public class ThermalReading
    {
        public string ZoneName { get; set; } = string.Empty;
        public double? TemperatureCelsius { get; set; }
    }
}
