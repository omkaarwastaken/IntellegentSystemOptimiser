using System;
using System.IO;
using IntellegentSystemOptimiser.Startup.Models;
using Microsoft.Win32;

namespace IntellegentSystemOptimiser.Startup.Execution
{
    // Turns a start-up app on or off using the same switch as Task Manager and Windows Settings. Nothing is
    // deleted or moved, so it can always be turned back on - from here or from Windows itself.
    public static class StartupSwitch
    {
        private const string ApprovedKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
        private const byte DefaultOn = 0x02;
        private const byte OffFlag = 0x01;

        public static bool IsOn(StartupCandidate candidate)
        {
            using var key = Hive(candidate).OpenSubKey(KeyPath(candidate));
            return key?.GetValue(ValueName(candidate)) is not byte[] { Length: > 0 } state || (state[0] & OffFlag) == 0;
        }

        public static void Set(StartupCandidate candidate, bool on)
        {
            using var key = Hive(candidate).CreateSubKey(KeyPath(candidate), writable: true);

            var current = key.GetValue(ValueName(candidate)) is byte[] { Length: > 0 } state ? state[0] : DefaultOn;

            // 12 bytes: the on/off state, then (when off) the time it was switched off.
            var value = new byte[12];
            value[0] = (byte)(on ? current & ~OffFlag : current | OffFlag);
            if (!on) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(value, 4);

            key.SetValue(ValueName(candidate), value, RegistryValueKind.Binary);
        }

        private static RegistryKey Hive(StartupCandidate candidate) => candidate.RegistryHive switch
        {
            "HKCU" => Registry.CurrentUser,
            "HKLM" => Registry.LocalMachine,
            _ => throw new ArgumentException("This kind of start-up item has no on/off switch.", nameof(candidate))
        };

        private static string KeyPath(StartupCandidate candidate)
        {
            if (candidate.Source == StartupSource.StartupFolder) return ApprovedKeyPath + @"\StartupFolder";

            var is32Bit = candidate.RegistryKeyPath?.Contains("Wow6432Node", StringComparison.OrdinalIgnoreCase) == true;
            return ApprovedKeyPath + (is32Bit ? @"\Run32" : @"\Run");
        }

        private static string ValueName(StartupCandidate candidate) =>
            candidate.Source == StartupSource.StartupFolder ? Path.GetFileName(candidate.Identifier) : candidate.Identifier;
    }
}