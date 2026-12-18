namespace IntellegentSystemOptimiser.Startup.Models
{
    public class StartupCandidate
    {
        public StartupSource Source { get; set; }

        // RunKey: registry value name. Service: service name. ScheduledTask: full task path. StartupFolder: file path.
        public string Identifier { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        // RunKey and StartupFolder: "HKCU" if it only affects this user, "HKLM" if it affects everyone on this
        // PC (which Windows only lets an administrator change).
        public string? RegistryHive { get; set; }

        public string? RegistryKeyPath { get; set; }

        // RunKey: the value's command string. StartupFolder: the shortcut's own path.
        public string? CommandOrTarget { get; set; }

        // The program that actually gets started, or null if that couldn't be worked out - in which case it's
        // treated as protected.
        public string? ProgramPath { get; set; }

        // False when it has already been switched off here, in Task Manager or in Windows Settings.
        public bool IsEnabled { get; set; } = true;
    }
}