using System;
using System.Collections.Generic;
using UtilitySuite.Shared.Common;
using IntellegentSystemOptimiser.Debloat.Models;
using IntellegentSystemOptimiser.Debloat.Validation;
using IntellegentSystemOptimiser.Enumerators;
using IntellegentSystemOptimiser.Safety;

namespace IntellegentSystemOptimiser.Debloat.Execution
{
    public class DebloatExecutor : IDebloatExecutor
    {
        private readonly IDebloatSafetyValidator _validator;
        private readonly IBackupService _backupService;
        private readonly DebloatOptions _options;

        public DebloatExecutor(IDebloatSafetyValidator validator, IBackupService backupService, DebloatOptions? options = null)
        {
            _validator = validator;
            _backupService = backupService;
            _options = options ?? new DebloatOptions();
        }

        public DebloatReport Execute(IEnumerable<AppxPackageInfo> packages)
        {
            var report = new DebloatReport();

            foreach (var package in packages)
            {
                var result = new DebloatItemResult { Name = package.Name, PackageFullName = package.PackageFullName };

                try
                {
                    result.SafetyDecision = _validator.Validate(package);
                    if (result.SafetyDecision != DebloatSafetyDecision.Approved)
                    {
                        result.Disposition = DebloatDisposition.Skipped;
                        result.Message = $"Skipped: {result.SafetyDecision}";
                        report.Items.Add(result);
                        continue;
                    }

                    _backupService.Record("Debloat", package.Name, package);

                    var removedAny = false;
                    string? failureMessage = null;

                    if (!string.IsNullOrWhiteSpace(package.PackageFullName))
                    {
                        var (exitCode, _, stdErr) = ProcessRunner.Run(
                            "powershell.exe",
                            new[] { "-NoProfile", "-Command", $"Remove-AppxPackage -Package '{Escape(package.PackageFullName)}'" },
                            timeoutMs: 60000);

                        if (exitCode == 0) removedAny = true;
                        else failureMessage = stdErr;
                    }

                    if (_options.RemoveProvisioned && package.IsProvisioned && !string.IsNullOrWhiteSpace(package.ProvisionedPackageName))
                    {
                        var (exitCode, _, stdErr) = ProcessRunner.Run(
                            "powershell.exe",
                            new[] { "-NoProfile", "-Command", $"Remove-AppxProvisionedPackage -Online -PackageName '{Escape(package.ProvisionedPackageName!)}'" },
                            timeoutMs: 60000);

                        if (exitCode == 0) removedAny = true;
                        else failureMessage ??= stdErr;
                    }

                    if (removedAny)
                    {
                        result.Disposition = DebloatDisposition.Removed;
                        result.Message = "Removed successfully.";
                    }
                    else
                    {
                        result.Disposition = DebloatDisposition.Failed;
                        result.Message = failureMessage ?? "Removal did not report success.";
                    }
                }
                catch (Exception ex)
                {
                    result.Disposition = DebloatDisposition.Failed;
                    result.Error = ex;
                    result.Message = ex.Message;
                }

                report.Items.Add(result);
            }

            return report;
        }

        private static string Escape(string value) => value.Replace("'", "''");
    }
}
