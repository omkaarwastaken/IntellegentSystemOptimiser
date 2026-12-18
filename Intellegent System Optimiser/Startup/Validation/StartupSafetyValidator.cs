using System;
using System.Collections.Generic;
using IntellegentSystemOptimiser.Startup.Models;
using UtilitySuite.Shared.ProcessSafety;

namespace IntellegentSystemOptimiser.Startup.Validation
{
    public class StartupSafetyValidator : IStartupSafetyValidator
    {
        // A "block the critical ones" denylist can never be complete enough here - a stock Windows install
        // routinely has 100+ auto-start services, nearly all of them legitimate OS/vendor plumbing (RPC, SAM,
        // Print Spooler, User Manager, Windows Search...). So unlike Run keys/Scheduled Tasks, services use the
        // same allow-list-only model as Debloat: only these well-known optional services can ever be approved,
        // everything else is left alone rather than guessed at.
        private static readonly HashSet<string> KnownNonEssentialServiceNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "XblAuthManager", "XblGameSave", "XboxGipSvc", "XboxNetApiSvc",
            "MapsBroker", "WMPNetworkSvc", "RetailDemo", "PhoneSvc", "WalletService",
            "diagnosticshub.standardcollector.service"
        };

        public StartupSafetyDecision Validate(StartupCandidate candidate)
        {
            var approved = candidate.Source switch
            {
                StartupSource.Service => KnownNonEssentialServiceNames.Contains(candidate.Identifier),

                // Everything from Microsoft - Windows itself, but also Office, Edge and Defender updates.
                StartupSource.ScheduledTask => !candidate.Identifier.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase),

                StartupSource.RunKey =>
                    candidate.RegistryKeyPath?.EndsWith(@"\CurrentVersion\Run", StringComparison.OrdinalIgnoreCase) == true
                    && IsOrdinaryApp(candidate),

                StartupSource.StartupFolder => IsOrdinaryApp(candidate),

                _ => false
            };

            return approved ? StartupSafetyDecision.Approved : StartupSafetyDecision.BlockedCriticalItem;
        }

        // Not part of Windows, security software, hardware support or accessibility - and we know what it is.
        private static bool IsOrdinaryApp(StartupCandidate candidate) =>
            ProtectedSoftware.Classify(candidate.ProgramPath) == ProtectionReason.None;
    }
}