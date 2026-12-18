namespace UtilitySuite.DriverHealthMonitor.Inventory.Models
{
    public class DriverInfo
    {
        public string DeviceName { get; set; } = string.Empty;
        public string DeviceClass { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public string DriverVersion { get; set; } = string.Empty;
        public string DriverDate { get; set; } = string.Empty;
        public string InfName { get; set; } = string.Empty;
        public bool IsSigned { get; set; }

        // Full path to the driver binary (e.g. C:\Windows\System32\drivers\VBoxMouse.sys) - lets a
        // crash dump's bare faulting-module file name be matched back to this inventory entry.
        public string DriverName { get; set; } = string.Empty;

        // Who actually published/signed the driver package - distinct from Manufacturer (which can be the
        // device's OEM rather than the driver author). Used to match against Windows Update's own driver
        // update entries, which report the same thing as DriverProvider.
        public string DriverProviderName { get; set; } = string.Empty;

        // Win32_PnPSignedDriver's HardWareID - the plug-and-play ID Windows Update matches a driver update
        // against (its DriverHardwareID). The most reliable key for "is there an update for this exact device".
        public string HardwareId { get; set; } = string.Empty;
    }
}
