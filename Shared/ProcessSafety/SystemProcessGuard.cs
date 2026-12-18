using System;
using System.Diagnostics;

namespace UtilitySuite.Shared.ProcessSafety
{
    // Decides whether a *running* program must be left alone. GracefulProcessTerminator asks this immediately
    // before closing anything, so no screen, menu or future feature can skip it.
    public static class SystemProcessGuard
    {
        private static readonly int CurrentSessionId = GetCurrentSessionId();

        public static ProtectionReason Check(Process process)
        {
            try
            {
                if (process.Id <= 4 || CoreSystemProcessNames.Names.Contains(process.ProcessName))
                {
                    return ProtectionReason.Windows;
                }

                // Never close ourselves.
                if (process.Id == Environment.ProcessId) return ProtectionReason.Windows;

                // Windows services, drivers and antivirus engines run in a separate session from the person
                // using the PC. Anything outside this session isn't an app they opened.
                if (process.SessionId != CurrentSessionId) return ProtectionReason.Windows;

                // Windows' own "ending this will crash the PC" flag.
                var critical = ProcessQuery.IsCritical(process.Id);
                if (critical == null) return ProtectionReason.Unidentified;
                if (critical.Value) return ProtectionReason.Windows;

                return ProtectedSoftware.ClassifyRunning(ProcessQuery.GetPath(process.Id));
            }
            catch
            {
                return ProtectionReason.Unidentified;
            }
        }

        private static int GetCurrentSessionId()
        {
            using var current = Process.GetCurrentProcess();
            return current.SessionId;
        }
    }
}