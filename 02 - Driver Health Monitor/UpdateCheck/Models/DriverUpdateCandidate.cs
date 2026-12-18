using System.Text.RegularExpressions;

namespace UtilitySuite.DriverHealthMonitor.UpdateCheck.Models
{
    // One entry from Windows Update's own driver-update search (Type='Driver', IsInstalled=0) - i.e. an
    // update Windows itself has already determined is available and compatible with this exact system.
    public class DriverUpdateCandidate
    {
        public string Title { get; set; } = string.Empty;
        public string DriverManufacturer { get; set; } = string.Empty;
        public string DriverProvider { get; set; } = string.Empty;
        public string DriverModel { get; set; } = string.Empty;
        public string DriverClass { get; set; } = string.Empty;
        public string HardwareId { get; set; } = string.Empty;
        public string DriverVerDate { get; set; } = string.Empty;

        // Windows Update doesn't expose a separate numeric "new version" field for a driver update - the
        // version is only ever present (if at all) embedded in Title, e.g. "Lenovo System Driver Update
        // (26.10.0.6)". Best-effort only: null when Title doesn't follow that convention.
        public string? AvailableVersion
        {
            get
            {
                var match = Regex.Match(Title, @"\(([\d]+(?:\.[\d]+){1,3})\)\s*$");
                return match.Success ? match.Groups[1].Value : null;
            }
        }
    }
}
