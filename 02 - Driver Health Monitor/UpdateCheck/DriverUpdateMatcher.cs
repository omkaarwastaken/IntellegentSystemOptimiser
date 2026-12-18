using System;
using System.Collections.Generic;
using UtilitySuite.DriverHealthMonitor.Inventory.Models;
using UtilitySuite.DriverHealthMonitor.UpdateCheck.Models;

namespace UtilitySuite.DriverHealthMonitor.UpdateCheck
{
    public static class DriverUpdateMatcher
    {
        // "Microsoft"/"Microsoft Corporation" covers in-box OS drivers; "(Standard ...)" covers the generic,
        // vendor-less class drivers Windows itself supplies for basic devices (e.g. "(Standard disk drives)") -
        // there's no third-party vendor to check either of these against, so both are out of scope by design,
        // not something we failed to check.
        public static bool IsMicrosoftOrGenericDriver(DriverInfo driver)
        {
            return IsMicrosoftOrGeneric(driver.Manufacturer) || IsMicrosoftOrGeneric(driver.DriverProviderName);
        }

        private static bool IsMicrosoftOrGeneric(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            var trimmed = name.Trim();
            return string.Equals(trimmed, "Microsoft", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Microsoft Corporation", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("(Standard", StringComparison.OrdinalIgnoreCase);
        }

        public static DriverUpdateReport Match(List<DriverInfo> installedDrivers, List<DriverUpdateCandidate> availableUpdates)
        {
            var report = new DriverUpdateReport();

            var updatesByHardwareId = new Dictionary<string, DriverUpdateCandidate>(StringComparer.OrdinalIgnoreCase);
            foreach (var update in availableUpdates)
            {
                if (!string.IsNullOrWhiteSpace(update.HardwareId) && !updatesByHardwareId.ContainsKey(update.HardwareId))
                {
                    updatesByHardwareId[update.HardwareId] = update;
                }
            }

            foreach (var driver in installedDrivers)
            {
                if (IsMicrosoftOrGenericDriver(driver))
                {
                    report.SkippedMicrosoftOrGenericCount++;
                    continue;
                }

                report.CheckedCount++;

                if (!string.IsNullOrWhiteSpace(driver.HardwareId) && updatesByHardwareId.TryGetValue(driver.HardwareId, out var match))
                {
                    report.UpdatesAvailable.Add(new DriverUpdateMatch { InstalledDriver = driver, AvailableUpdate = match });
                }
                else
                {
                    report.UpToDateCount++;
                }
            }

            return report;
        }
    }
}
