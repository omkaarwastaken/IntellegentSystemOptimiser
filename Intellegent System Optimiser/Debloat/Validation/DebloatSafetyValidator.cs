using System;
using System.Collections.Generic;
using IntellegentSystemOptimiser.Debloat.Models;
using IntellegentSystemOptimiser.Enumerators;

namespace IntellegentSystemOptimiser.Debloat.Validation
{
    public class DebloatSafetyValidator : IDebloatSafetyValidator
    {
        // Hard-excluded even if the allow list below were ever mistakenly extended to include one of these -
        // defense in depth, matching the layered checks CleanupSafetyValidator already does (scope AND protected-path).
        private static readonly HashSet<string> CriticalPackageNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft.WindowsCalculator", "Microsoft.WindowsStore", "Microsoft.WindowsCamera",
            "Microsoft.WindowsNotepad", "Microsoft.WindowsTerminal", "Microsoft.WindowsAlarms",
            "Microsoft.WindowsSoundRecorder", "Microsoft.SecHealthUI", "Microsoft.DesktopAppInstaller",
            "Microsoft.StorePurchaseApp", "Microsoft.VCLibs", "Microsoft.UI.Xaml", "Microsoft.Paint",
            "Microsoft.ScreenSketch", "Microsoft.Photos", "Microsoft.WindowsAppRuntime",
            "Microsoft.NET.Native.Framework", "Microsoft.NET.Native.Runtime",
            "Microsoft.HEIFImageExtension", "Microsoft.VP9VideoExtensions",
            "Microsoft.WebMediaExtensions", "Microsoft.WebpImageExtension",

            // Look optional, but other things rely on them: Windows 11 opens its troubleshooters in Get Help and
            // plays music and videos in Media Player (still called "ZuneMusic" inside), games sign in through the
            // Xbox identity components, and Windows shows an error each time a game starts if Game Bar is missing.
            "Microsoft.GetHelp", "Microsoft.ZuneMusic", "Microsoft.XboxIdentityProvider", "Microsoft.Xbox.TCUI",
            "Microsoft.XboxSpeechToTextOverlay", "Microsoft.XboxGameOverlay", "Microsoft.XboxGamingOverlay"
        };

        // Curated, conservative allow list - only packages here can ever be approved. Anything not listed is left
        // alone rather than guessed at, matching the "known, safe-to-delete only" requirement.
        private static readonly HashSet<string> KnownBloatPackageNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft.BingWeather", "Microsoft.BingNews", "Microsoft.BingFinance",
            "Microsoft.Getstarted", "Microsoft.MicrosoftSolitaireCollection",
            "Microsoft.MixedReality.Portal", "Microsoft.People", "Microsoft.Wallet",
            "Microsoft.WindowsFeedbackHub", "Microsoft.YourPhone",
            "Microsoft.ZuneVideo", "Microsoft.XboxApp",
            "Microsoft.Microsoft3DViewer", "Microsoft.MSPaint",
            "Microsoft.Print3D", "Microsoft.SkypeApp", "Microsoft.Todos", "MicrosoftTeams",
            "Microsoft.549981C3F5F10", "Microsoft.MicrosoftOfficeHub", "Clipchamp.Clipchamp",
            "Microsoft.GamingApp", "Microsoft.PowerAutomateDesktop"
        };

        public DebloatSafetyDecision Validate(AppxPackageInfo package)
        {
            if (package == null || string.IsNullOrWhiteSpace(package.Name))
            {
                return DebloatSafetyDecision.BlockedNotOnAllowList;
            }

            if (package.IsSystemComponent || CriticalPackageNames.Contains(package.Name))
            {
                return DebloatSafetyDecision.BlockedCriticalPackage;
            }

            return KnownBloatPackageNames.Contains(package.Name)
                ? DebloatSafetyDecision.Approved
                : DebloatSafetyDecision.BlockedNotOnAllowList;
        }
    }
}
