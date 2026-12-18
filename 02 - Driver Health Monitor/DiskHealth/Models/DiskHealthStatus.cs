namespace UtilitySuite.DriverHealthMonitor.DiskHealth.Models
{
    public class DiskHealthStatus
    {
        public string InstanceName { get; set; } = string.Empty;
        public bool PredictFailure { get; set; }
    }
}
