using System.Collections.Generic;

namespace UtilitySuite.DriverHealthMonitor.BugCheckReference
{
    // Curated subset of Microsoft's Bug Check Code Reference, limited to codes that are typically driver-caused.
    // Source: https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/bug-check-code-reference2
    public static class DriverRelatedBugChecks
    {
        public static readonly Dictionary<uint, string> Descriptions = new()
        {
            [0x1E] = "KMODE_EXCEPTION_NOT_HANDLED - a kernel-mode driver raised an exception the system didn't handle.",
            [0x3B] = "SYSTEM_SERVICE_EXCEPTION - an exception happened while executing a system service routine, commonly a driver.",
            [0x50] = "PAGE_FAULT_IN_NONPAGED_AREA - invalid system memory access, often a faulty driver or failing RAM.",
            [0x7E] = "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED - a system thread (frequently a driver) raised an unhandled exception.",
            [0x9F] = "DRIVER_POWER_STATE_FAILURE - a driver failed to complete a power transition (sleep/wake) in time.",
            [0xC4] = "DRIVER_VERIFIER_DETECTED_VIOLATION - Driver Verifier caught a driver breaking a driver-model rule, live.",
            [0xD1] = "DRIVER_IRQL_NOT_LESS_OR_EQUAL - a driver accessed pageable memory, or an invalid address, at too high an IRQL."
        };

        public static string Describe(uint bugCheckCode) =>
            Descriptions.TryGetValue(bugCheckCode, out var description)
                ? description
                : $"Bug check 0x{bugCheckCode:X8} - not in the curated driver-fault list; see Microsoft's full Bug Check Code Reference.";
    }
}
