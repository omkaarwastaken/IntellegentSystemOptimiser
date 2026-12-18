using System.Collections.Generic;

namespace UtilitySuite.CrashAnalyzer.Reporting
{
    public class BugCheckCatalogEntry
    {
        public string Description { get; set; } = string.Empty;
        public string RecommendedAction { get; set; } = string.Empty;

        // The same advice for someone who has never heard of a driver.
        public string PlainAdvice { get; set; } = BugCheckCatalog.DeviceAdvice;
    }

    // Curated mirror of Microsoft's Bug Check Code Reference - kept local rather than fetched live.
    // Source: https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-code-reference2
    public static class BugCheckCatalog
    {
        public const string DeviceAdvice =
            "This is usually caused by out-of-date device software. Checking for device updates is the best first step.";

        private const string MemoryAdvice =
            "This can be a sign of faulty memory. Windows has a free test: search for \"Windows Memory Diagnostic\" in the Start menu.";

        private const string WindowsAdvice =
            "Part of Windows stopped unexpectedly. \"Repair Windows\" on the first screen is a good next step.";

        public static readonly Dictionary<uint, BugCheckCatalogEntry> Entries = new()
        {
            [0x1E] = new() { Description = "KMODE_EXCEPTION_NOT_HANDLED", RecommendedAction = "Usually a driver fault - check the faulting module below and update or roll back that driver." },
            [0x3B] = new() { Description = "SYSTEM_SERVICE_EXCEPTION", RecommendedAction = "Often a driver issue - update the faulting driver; if unclear, run Driver Verifier against recently-changed drivers." },
            [0x50] = new() { Description = "PAGE_FAULT_IN_NONPAGED_AREA", RecommendedAction = "Update the faulting driver, and run a memory test (Windows Memory Diagnostic) to rule out failing RAM.", PlainAdvice = MemoryAdvice },
            [0x7E] = new() { Description = "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", RecommendedAction = "Update the faulting driver named below." },
            [0x9F] = new() { Description = "DRIVER_POWER_STATE_FAILURE", RecommendedAction = "A driver failed to handle sleep/wake - update it, especially if this follows a laptop sleep/resume." },
            [0xC4] = new() { Description = "DRIVER_VERIFIER_DETECTED_VIOLATION", RecommendedAction = "Driver Verifier caught the driver named below breaking the rules live - that driver needs an update or removal." },
            [0xD1] = new() { Description = "DRIVER_IRQL_NOT_LESS_OR_EQUAL", RecommendedAction = "Update the faulting driver named below; this is almost always driver, not hardware." },
            [0x133] = new() { Description = "DPC_WATCHDOG_VIOLATION", RecommendedAction = "A driver held the CPU too long in a DPC - update storage/chipset drivers first; SSD firmware is a common cause." },
            [0x139] = new() { Description = "KERNEL_SECURITY_CHECK_FAILURE", RecommendedAction = "Memory corruption detected - run a memory test and update recently-changed drivers.", PlainAdvice = MemoryAdvice },
            [0xEF] = new() { Description = "CRITICAL_PROCESS_DIED", RecommendedAction = "A critical system process exited unexpectedly - check for recent driver/software changes and run 'sfc /scannow'.", PlainAdvice = WindowsAdvice }
        };

        public static BugCheckCatalogEntry Describe(uint bugCheckCode) =>
            Entries.TryGetValue(bugCheckCode, out var entry)
                ? entry
                : new BugCheckCatalogEntry
                {
                    Description = $"Bug check 0x{bugCheckCode:X8}",
                    RecommendedAction = "Not in the curated list - see Microsoft's full Bug Check Code Reference for this code."
                };
    }
}
