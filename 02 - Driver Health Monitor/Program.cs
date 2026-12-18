using System;
using System.IO;
using System.Linq;
using UtilitySuite.CrashAnalyzer.Ingestion;
using UtilitySuite.DriverHealthMonitor.BugCheckReference;
using UtilitySuite.DriverHealthMonitor.DiskHealth;
using UtilitySuite.DriverHealthMonitor.Inventory;
using UtilitySuite.DriverHealthMonitor.Temperature;
using UtilitySuite.DriverHealthMonitor.UpdateCheck;

namespace UtilitySuite.DriverHealthMonitor
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // Launched directly with no arguments - show a menu of the (all read-only) views instead
            // of silently defaulting to the inventory view below. Explicit arguments still run that
            // single view directly, for scripting/automation and for the UtilitySuite menu.
            if (args.Length == 0)
            {
                RunInteractiveMenu();
                return;
            }

            Run(args);
        }

        public static void RunInteractiveMenu()
        {
            while (true)
            {
                Console.WriteLine("Driver Health Monitor");
                Console.WriteLine("======================");
                Console.WriteLine("This component is read-only - it only ever recommends, it never installs,");
                Console.WriteLine("downloads, or applies a driver change itself.");
                Console.WriteLine();
                Console.WriteLine("1. Driver inventory");
                Console.WriteLine("2. Thermal zones");
                Console.WriteLine("3. Disk health / SMART failure prediction");
                Console.WriteLine("4. Correlate a crash dump with installed drivers");
                Console.WriteLine("5. Check for driver updates (via Windows Update)");
                Console.WriteLine("0. Exit");
                Console.WriteLine();
                Console.Write("Select an option: ");

                var selection = Console.ReadLine()?.Trim();
                switch (selection)
                {
                    case "0":
                        return;
                    case "1":
                        RunInventory();
                        break;
                    case "2":
                        RunTemperature();
                        break;
                    case "3":
                        RunDiskHealth();
                        break;
                    case "4":
                        RunCrashCorrelation();
                        break;
                    case "5":
                        RunDriverUpdateCheck();
                        break;
                    default:
                        Console.WriteLine("Invalid selection.");
                        break;
                }

                Console.WriteLine();
                Console.Write("Press any key to continue...");
                Console.ReadKey();
                Console.Clear();
            }
        }

        public static void Run(string[] args)
        {
            if (args.Any(a => string.Equals(a, "temperature", StringComparison.OrdinalIgnoreCase)))
            {
                RunTemperature();
                return;
            }

            if (args.Any(a => string.Equals(a, "diskhealth", StringComparison.OrdinalIgnoreCase)))
            {
                RunDiskHealth();
                return;
            }

            if (args.Any(a => string.Equals(a, "driverupdates", StringComparison.OrdinalIgnoreCase)))
            {
                RunDriverUpdateCheck();
                return;
            }

            RunInventory();
        }

        // Default mode: read-only driver inventory. No changes are ever made here - see UpdateSafety.DriverBackupService
        // for the (also non-mutating-by-default) export/backup step that would precede a user-applied update.
        private static void RunInventory()
        {
            Console.WriteLine("Driver Health Monitor - installed driver inventory (read-only)");
            Console.WriteLine();

            var scanner = new DriverInventoryScanner();
            var drivers = scanner.ScanInstalledDrivers();

            if (drivers.Count == 0)
            {
                Console.WriteLine("No drivers found (or the WMI query failed).");
                return;
            }

            foreach (var driver in drivers.OrderBy(d => d.DeviceClass).ThenBy(d => d.DeviceName))
            {
                var signed = driver.IsSigned ? "signed" : "UNSIGNED";
                Console.WriteLine($"[{driver.DeviceClass}] {driver.DeviceName} - v{driver.DriverVersion} ({driver.DriverDate}, {signed}, {driver.Manufacturer})");
            }

            Console.WriteLine();
            Console.WriteLine($"{drivers.Count} driver(s) listed. Run with 'temperature', 'diskhealth', or 'driverupdates' for those checks.");
        }

        // Checks installed, non-Microsoft drivers against Windows Update's own driver-update search - the
        // same mechanism behind Windows' "optional updates", and the only update-availability check that
        // doesn't involve scraping a vendor's website. Still entirely read-only: only ever searches, never
        // downloads or installs anything it finds. See WindowsUpdateDriverChecker for why this approach
        // was chosen and DriverUpdateMatcher for the Microsoft/generic-driver skip rule.
        private static void RunDriverUpdateCheck()
        {
            Console.WriteLine("Driver Health Monitor - driver update check (read-only; Microsoft/Windows-signed and generic");
            Console.WriteLine("class drivers are skipped - there's no third-party vendor to check those against)");
            Console.WriteLine();

            var drivers = new DriverInventoryScanner().ScanInstalledDrivers();
            if (drivers.Count == 0)
            {
                Console.WriteLine("No drivers found (or the WMI query failed).");
                return;
            }

            Console.WriteLine("Asking Windows Update for available driver updates - this can take a minute or more...");
            var searchResult = new WindowsUpdateDriverChecker().SearchAvailableDriverUpdates();

            if (!searchResult.Success)
            {
                Console.WriteLine($"Could not check for driver updates: {searchResult.Message}");
                return;
            }

            var report = DriverUpdateMatcher.Match(drivers, searchResult.Updates);

            if (report.UpdatesAvailable.Count == 0)
            {
                Console.WriteLine("No updates available - every checked driver matches the latest version Windows Update knows about.");
            }
            else
            {
                Console.WriteLine($"{report.UpdatesAvailable.Count} driver(s) with an update available:");
                Console.WriteLine();
                foreach (var match in report.UpdatesAvailable.OrderBy(m => m.InstalledDriver.DeviceName))
                {
                    var d = match.InstalledDriver;
                    var u = match.AvailableUpdate;
                    var availableVersion = u.AvailableVersion ?? "see title";
                    Console.WriteLine($"[{d.DeviceClass}] {d.DeviceName} ({d.Manufacturer})");
                    Console.WriteLine($"    Installed: v{d.DriverVersion}  ({d.DriverDate})");
                    Console.WriteLine($"    Available: v{availableVersion}  - \"{u.Title}\"");
                    Console.WriteLine();
                }
            }

            Console.WriteLine("----------------------------------------");
            Console.WriteLine($"{report.CheckedCount} driver(s) checked (non-Microsoft, non-generic).");
            Console.WriteLine($"{report.UpToDateCount} up to date.");
            Console.WriteLine($"{report.UpdatesAvailable.Count} with an update available.");
            Console.WriteLine($"{report.SkippedMicrosoftOrGenericCount} skipped (Microsoft/Windows-signed or generic class driver - no vendor to check).");
        }

        private static void RunTemperature()
        {
            Console.WriteLine("Driver Health Monitor - thermal zones (WMI baseline; see README for LibreHardwareMonitor integration)");
            Console.WriteLine();

            var reader = new WmiThermalReader();
            var readings = reader.ReadZones();

            if (readings.Count == 0)
            {
                Console.WriteLine("No ACPI thermal zones exposed on this system.");
                return;
            }

            foreach (var reading in readings)
            {
                var temp = reading.TemperatureCelsius.HasValue ? $"{reading.TemperatureCelsius:F1} C" : "unknown";
                Console.WriteLine($"  {reading.ZoneName}: {temp}");
            }
        }

        private static void RunDiskHealth()
        {
            Console.WriteLine("Driver Health Monitor - SMART failure prediction (read-only)");
            Console.WriteLine();

            var predictor = new SmartFailurePredictor();
            var statuses = predictor.CheckAll();

            if (statuses.Count == 0)
            {
                Console.WriteLine("No SMART failure-prediction data available (unsupported controller/driver, e.g. many NVMe stacks).");
                return;
            }

            foreach (var status in statuses)
            {
                var flag = status.PredictFailure ? "FAILURE PREDICTED" : "ok";
                Console.WriteLine($"  {status.InstanceName}: {flag}");
            }
        }

        // Cross-references a crash dump's faulting module against the installed-driver inventory, so a
        // driver-attributed crash (e.g. via Driver Verifier) shows manufacturer/version/signed status
        // instead of just a bare file name - see DriverCrashCorrelator. Still entirely read-only.
        private static void RunCrashCorrelation()
        {
            Console.WriteLine("Driver Health Monitor - crash/driver correlation (read-only)");
            Console.WriteLine();

            var anyFound = false;
            foreach (var (label, folder) in MinidumpLocator.KnownFolders)
            {
                var dumps = MinidumpLocator.FindDumps(folder);
                if (dumps.Count == 0) continue;

                anyFound = true;
                Console.WriteLine($"{label} ({folder}):");
                foreach (var dump in dumps)
                {
                    Console.WriteLine($"  {File.GetLastWriteTimeUtc(dump):u}  {dump}");
                }
            }

            if (!anyFound)
            {
                Console.WriteLine("No minidumps found in either known location (C:\\Windows\\Minidump or %LOCALAPPDATA%\\CrashDumps).");
                return;
            }

            Console.WriteLine();
            Console.Write("Full path of a dump to correlate (or press Enter to cancel): ");
            var dumpPath = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(dumpPath))
            {
                Console.WriteLine("Canceled.");
                return;
            }

            var summary = new UtilitySuite.CrashAnalyzer.Ingestion.CdbMinidumpAnalyzer().Analyze(dumpPath);
            if (!summary.AnalyzerAvailable)
            {
                Console.WriteLine(summary.Message);
                return;
            }

            var drivers = new DriverInventoryScanner().ScanInstalledDrivers();
            var match = DriverCrashCorrelator.Correlate(summary, drivers);

            if (match.BugCheckDescription != null)
            {
                Console.WriteLine($"Bug check: {match.BugCheckDescription}");
            }
            else
            {
                Console.WriteLine("No bug check code in this dump - likely an application crash, not a driver/kernel fault.");
            }

            if (summary.FaultingModule != null)
            {
                Console.WriteLine($"Faulting module: {summary.FaultingModule}");
            }

            if (match.MatchedDriver != null)
            {
                var d = match.MatchedDriver;
                var signed = d.IsSigned ? "signed" : "UNSIGNED";
                Console.WriteLine($"Matches installed driver: {d.DeviceName} - v{d.DriverVersion} ({d.DriverDate}, {signed}, {d.Manufacturer})");
                Console.WriteLine("Suggested next step: update or roll back this driver.");
            }
            else if (summary.FaultingModule != null)
            {
                Console.WriteLine("No match in the installed-driver inventory (may be a core OS file rather than a third-party driver).");
            }
        }
    }
}
