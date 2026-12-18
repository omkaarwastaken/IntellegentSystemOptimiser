using System;
using System.Collections.Generic;

namespace UtilitySuite.Shared.ProcessSafety
{
    // First line of defence only: names Windows itself uses. SystemProcessGuard goes on to check where a program
    // lives, who made it, which session it runs in and whether Windows marks it as critical, so a process that's
    // missing from this list is still protected.
    public static class CoreSystemProcessNames
    {
        public static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "System", "Secure System", "Registry", "Memory Compression", "MemCompression",
            "smss", "csrss", "wininit", "winlogon", "services", "lsass", "LsaIso", "NgcIso", "svchost",
            "fontdrvhost", "dwm", "spoolsv", "WUDFHost", "WUDFCompanionHost", "conhost", "explorer",
            "audiodg", "dasHost", "dllhost", "taskhostw", "WmiPrvSE", "WmiApSrv", "unsecapp", "wlanext",
            "AggregatorHost", "TrustedInstaller", "TiWorker", "msiexec", "MoUsoCoreWorker", "UserOOBEBroker",

            // Windows Security / Microsoft Defender
            "MsMpEng", "MpDefenderCoreService", "NisSrv", "MsSense", "SecurityHealthService",
            "SecurityHealthSystray", "SecurityHealthHost", "SgrmBroker", "smartscreen", "DefenderSessionHelper",

            // The Windows desktop itself. These run without a window by design, so they'd otherwise look unused,
            // but closing one breaks Start menu search, the lock screen, typing, or similar.
            "sihost", "ShellExperienceHost", "ShellHost", "StartMenuExperienceHost",
            "SearchHost", "SearchIndexer", "SearchFilterHost", "SearchProtocolHost",
            "RuntimeBroker", "ApplicationFrameHost", "TextInputHost", "ctfmon", "SystemSettings",
            "LockApp", "LogonUI", "CrossDeviceResume", "CrossDeviceService", "AppActions",

            // Built-in accessibility tools
            "Narrator", "Magnify", "osk", "AtBroker"
        };
    }
}