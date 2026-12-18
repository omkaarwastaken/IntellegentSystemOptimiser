using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UtilitySuite.Shared.Common;

namespace IntellegentSystemOptimiser.Repair
{
    public class WindowsRepairWorkflowService
    {
        private readonly ICbsLogParser? _logParser;
        private readonly WindowsRepairWorkflowOptions _options;

        public WindowsRepairWorkflowService(ICbsLogParser? logParser = null, WindowsRepairWorkflowOptions? options = null)
        {
            _logParser = logParser;
            _options = options ?? new WindowsRepairWorkflowOptions();
        }

        public async Task<RepairWorkflowReport> RunAsync(CancellationToken cancellationToken = default, IProgress<RepairPhase>? progress = null)
        {
            var report = new RepairWorkflowReport
            {
                RequiresElevation = true
            };

            progress?.Report(RepairPhase.ScanHealth);
            report.Phases.Add(await RunDismPhaseAsync(
                RepairPhase.ScanHealth,
                new[] { "/Online", "/Cleanup-Image", "/ScanHealth" },
                cancellationToken).ConfigureAwait(false));

            progress?.Report(RepairPhase.RestoreHealth);
            report.Phases.Add(await RunDismPhaseAsync(
                RepairPhase.RestoreHealth,
                BuildRestoreHealthArguments(),
                cancellationToken).ConfigureAwait(false));

            progress?.Report(RepairPhase.SystemFileCheck);
            report.Phases.Add(await RunSfcPhaseAsync(cancellationToken).ConfigureAwait(false));

            return report;
        }

        private string[] BuildRestoreHealthArguments()
        {
            var arguments = new List<string>
            {
                "/Online",
                "/Cleanup-Image",
                "/RestoreHealth"
            };

            if (!string.IsNullOrWhiteSpace(_options.SourcePath))
            {
                arguments.Add($"/Source:{_options.SourcePath}");

                if (_options.UseLimitAccess)
                {
                    arguments.Add("/LimitAccess");
                }
            }

            return arguments.ToArray();
        }

        private async Task<RepairPhaseResult> RunDismPhaseAsync(RepairPhase phase, IEnumerable<string> arguments, CancellationToken cancellationToken)
        {
            return await RunProcessPhaseAsync(
                phase,
                "dism.exe",
                arguments,
                cancellationToken).ConfigureAwait(false);
        }

        private async Task<RepairPhaseResult> RunSfcPhaseAsync(CancellationToken cancellationToken)
        {
            return await RunProcessPhaseAsync(
                RepairPhase.SystemFileCheck,
                "sfc.exe",
                new[] { "/scannow" },
                cancellationToken).ConfigureAwait(false);
        }

        private async Task<RepairPhaseResult> RunProcessPhaseAsync(
            RepairPhase phase,
            string fileName,
            IEnumerable<string> arguments,
            CancellationToken cancellationToken)
        {
            var startedAt = DateTimeOffset.UtcNow;
            var commandLine = BuildCommandLine(fileName, arguments);

            var startInfo = new ProcessStartInfo
            {
                FileName = SystemTools.Resolve(fileName),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = new Process { StartInfo = startInfo };

            try
            {
                if (!process.Start())
                {
                    return CreateFailedResult(phase, commandLine, startedAt, "Failed to start process.");
                }

                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();

                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

                var result = new RepairPhaseResult
                {
                    Phase = phase,
                    CommandLine = commandLine,
                    ExitCode = process.ExitCode,
                    StartedAt = startedAt,
                    EndedAt = DateTimeOffset.UtcNow,
                    StandardOutput = await outputTask.ConfigureAwait(false),
                    StandardError = await errorTask.ConfigureAwait(false)
                };

                if (_logParser != null)
                {
                    result.Findings.AddRange(_logParser.ParseFindings(startedAt, _options.CbsLogPath));
                }

                return result;
            }
            catch (OperationCanceledException)
            {
                return CreateFailedResult(phase, commandLine, startedAt, "Operation canceled.");
            }
            catch (Exception ex)
            {
                return CreateFailedResult(phase, commandLine, startedAt, ex.Message);
            }
        }

        private static string BuildCommandLine(string fileName, IEnumerable<string> arguments)
        {
            return $"{fileName} {string.Join(" ", arguments)}";
        }

        private static RepairPhaseResult CreateFailedResult(RepairPhase phase, string commandLine, DateTimeOffset startedAt, string message)
        {
            return new RepairPhaseResult
            {
                Phase = phase,
                CommandLine = commandLine,
                ExitCode = null,
                StartedAt = startedAt,
                EndedAt = DateTimeOffset.UtcNow,
                StandardError = message,
                Findings = new List<RepairFinding>()
            };
        }
    }
}