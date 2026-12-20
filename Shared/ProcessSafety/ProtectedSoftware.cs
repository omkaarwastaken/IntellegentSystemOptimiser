using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace UtilitySuite.Shared.ProcessSafety
{
    public enum ProtectionReason
    {
        None,
        Windows,
        Security,
        Hardware,
        Accessibility,
        VirtualMachine,

        // We could not find out what this is. Treated exactly like a system file: if we can't tell what
        // something does, we have no business offering to close or switch it off.
        Unidentified
    }

    // The single place that answers "is this program something the PC needs?". Used for running programs and
    // for start-up programs alike, so both features always agree.
    //
    // It deliberately errs towards protecting too much. Wrongly protecting an ordinary app only means it isn't
    // offered; wrongly offering an antivirus or a graphics driver could break someone's PC.
    public static class ProtectedSoftware
    {
        private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        private static readonly string[] SecurityFolders =
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender Advanced Threat Protection"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Defender"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows Defender")
        };

        private static readonly Regex WindowsProduct = new(
            @"Windows\S*\s+Operating System|GameInput|WebView2|Edge Update",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex Security = WordList(
            "Defender", "Windows Security", "Antivirus", "Anti-virus", "Antimalware", "Firewall", "Endpoint Security",
            "Norton", "NortonLifeLock", "Symantec", "Gen Digital", "McAfee", "Trellix", "Avast", "AVG", "Avira",
            "Bitdefender", "Kaspersky", "ESET", "Malwarebytes", "Sophos", "Trend Micro", "Panda Security",
            "F-Secure", "WithSecure", "Webroot", "CrowdStrike", "SentinelOne", "Carbon Black", "Cylance", "Comodo",
            "Check Point", "ZoneAlarm", "Quick Heal", "K7 Computing", "Fortinet", "Palo Alto Networks", "Emsisoft",
            "G DATA", "Dr.Web", "AhnLab", "Qihoo", "Bkav",
            // Closing one of these can quietly take away someone's privacy, or lock them out of their files.
            "WireGuard", "Tailscale", "Zscaler", "Cloudflare WARP", "AnyConnect", "Cisco Secure Client", "VeraCrypt", "Cryptomator",
            "1Password", "Bitwarden", "KeePass", "KeePassXC");

        // Matches "NordVPN" and "Proton VPN" alike.
        private static readonly Regex Vpn = new(@"VPN(?![a-z0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex Hardware = WordList(
            "NVIDIA", "Intel", "AMD", "Advanced Micro Devices", "Realtek", "Synaptics", "ELAN", "ELAN Microelectronics",
            "Qualcomm", "MediaTek", "Broadcom", "Dolby", "DTS", "Waves Audio", "Nahimic", "A-Volute", "Conexant",
            "Cirrus Logic", "Goodix", "Alps", "Lenovo", "Dell", "HP", "Hewlett-Packard", "ASUS", "ASUSTeK", "Acer",
            "Micro-Star", "MSI", "Samsung Electronics", "Toshiba", "Dynabook", "Fujitsu", "Razer", "Logitech",
            "Wacom", "Nefarius", "Windows Driver Kit", "DDK provider",
            // These can be in charge of cooling fans or power limits.
            "Afterburner", "RivaTuner", "Corsair", "NZXT", "Gigabyte", "EVGA", "SpeedFan", "FanControl", "Fan Control",
            "Argus Monitor", "ThrottleStop");

        private static readonly string HelperFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Utility Suite");

        private static readonly Regex Accessibility = WordList(
            "NVDA", "NV Access", "JAWS", "Freedom Scientific", "Vispero", "ZoomText", "Dolphin Computer Access",
            "Tobii", "Dragon NaturallySpeaking");

        private static readonly Regex VirtualMachine = WordList(
            "VirtualBox", "VMware", "Docker", "QEMU", "Hyper-V", "Parallels");

        public static ProtectionReason Classify(string? executablePath)
        {
            if (string.IsNullOrWhiteSpace(executablePath)) return ProtectionReason.Unidentified;

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(executablePath);
            }
            catch
            {
                return ProtectionReason.Unidentified;
            }

            if (IsInside(fullPath, WindowsFolder)) return ProtectionReason.Windows;

            // Our own helper (see UtilitySuite\Remote\HelperSetup.cs). Closing it, or keeping it from starting, would cut
            // the user off from a PC they look after from another one. They switch it off under My PCs instead.
            if (IsInside(fullPath, HelperFolder)) return ProtectionReason.Windows;
            if (SecurityFolders.Any(folder => IsInside(fullPath, folder))) return ProtectionReason.Security;

            // Store packages that are part of Windows itself rather than apps someone installed.
            if (fullPath.Contains(@"\WindowsApps\MicrosoftWindows.", StringComparison.OrdinalIgnoreCase)
                || fullPath.Contains(@"\WindowsApps\Microsoft.Windows.", StringComparison.OrdinalIgnoreCase)
                || fullPath.Contains(@"\WindowsApps\Microsoft.SecHealthUI", StringComparison.OrdinalIgnoreCase)
                || fullPath.Contains(@"\SystemApps\", StringComparison.OrdinalIgnoreCase))
            {
                return ProtectionReason.Windows;
            }

            FileVersionInfo info;
            try
            {
                if (!File.Exists(fullPath)) return ProtectionReason.Unidentified;
                info = FileVersionInfo.GetVersionInfo(fullPath);
            }
            catch
            {
                return ProtectionReason.Unidentified;
            }

            var signer = GetSigner(fullPath);
            var reason = ClassifyDetails(string.Join(" | ",
                info.CompanyName, info.ProductName, info.FileDescription, Path.GetFileName(fullPath), signer, GetInstallFolder(fullPath)));
            if (reason != ProtectionReason.None) return reason;

            return string.IsNullOrWhiteSpace(info.CompanyName) && signer == null ? ProtectionReason.Unidentified : ProtectionReason.None;
        }

        // For programs that are running. Much of what Microsoft runs in the background is a part that other apps or
        // Windows itself rely on, and it isn't possible to tell which from the outside, so all of it is left alone.
        // (Start-up apps are different: switching off Teams or Edge there is safe, and easy to undo.)
        public static ProtectionReason ClassifyRunning(string? executablePath)
        {
            var reason = Classify(executablePath);
            if (reason != ProtectionReason.None) return reason;

            return GetMaker(executablePath!)?.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) == true
                ? ProtectionReason.Windows
                : ProtectionReason.None;
        }

        // Who made a program: what the file says, or failing that, who signed it. Null if neither tells us.
        public static string? GetMaker(string executablePath)
        {
            var company = FileVersionInfo.GetVersionInfo(executablePath).CompanyName;
            return string.IsNullOrWhiteSpace(company) ? GetSigner(executablePath) : company.Trim();
        }

        // Split out so the name rules can be tested without needing every vendor's program installed.
        public static ProtectionReason ClassifyDetails(string details)
        {
            if (WindowsProduct.IsMatch(details)) return ProtectionReason.Windows;
            if (Security.IsMatch(details) || Vpn.IsMatch(details)) return ProtectionReason.Security;
            if (Accessibility.IsMatch(details)) return ProtectionReason.Accessibility;
            if (VirtualMachine.IsMatch(details)) return ProtectionReason.VirtualMachine;
            if (Hardware.IsMatch(details)) return ProtectionReason.Hardware;
            return ProtectionReason.None;
        }

        // Only used to recognise a name, never as proof that a file is genuine, so the signature isn't verified here.
        private static string? GetSigner(string path)
        {
            try
            {
                using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
                var name = certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
                return string.IsNullOrWhiteSpace(name) ? null : name;
            }
            catch (CryptographicException)
            {
                return null; // not signed
            }
        }

        // "NVIDIA Corporation\NvContainer" for a program in Program Files. Some drivers only say who made them there.
        private static string GetInstallFolder(string path)
        {
            foreach (var root in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                var folder = Environment.GetFolderPath(root);
                if (IsInside(path, folder)) return Path.GetRelativePath(folder, Path.GetDirectoryName(path)!);
            }

            return "";
        }

        private static bool IsInside(string path, string folder) =>
            folder.Length > 0
            && path.StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        // Whole words only, so "Intel" doesn't match "Intelligent" and "HP" doesn't match "php".
        private static Regex WordList(params string[] words) => new(
            @"(?<![A-Za-z0-9])(?:" + string.Join("|", words.Select(Regex.Escape)) + @")(?![A-Za-z0-9])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}