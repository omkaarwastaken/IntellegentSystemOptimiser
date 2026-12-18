using System;
using System.Collections.Generic;
using System.Linq;
using UtilitySuite.BackgroundProcessIntelligence.Enumeration;
using UtilitySuite.BackgroundProcessIntelligence.Enumeration.Models;
using UtilitySuite.BackgroundProcessIntelligence.Explanation;
using UtilitySuite.BackgroundProcessIntelligence.History;
using UtilitySuite.BackgroundProcessIntelligence.Reputation;
using UtilitySuite.Shared.CodeSigning;
using UtilitySuite.Shared.ProcessSafety;
using UtilitySuite.Shared.ProcessSafety.Models;

namespace UtilitySuite.BackgroundProcessIntelligence
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // Launched directly with no arguments - ask what to do instead of silently falling
            // through to the read-only list below. Explicit arguments still run that single mode
            // directly, for scripting/automation and for the UtilitySuite menu.
            if (args.Length == 0)
            {
                RunInteractiveMenu();
                return;
            }

            Run(args);
        }

        public static void RunInteractiveMenu()
        {
            while (true)
            {
                Console.WriteLine("Background Process Intelligence");
                Console.WriteLine("================================");
                Console.WriteLine("1. Scan for unnecessary background processes (flags candidates, prompts to close)");
                Console.WriteLine("2. List all processes (read-only, no changes made)");
                Console.WriteLine("3. Sample a process's CPU/RAM over time (read-only)");
                Console.WriteLine("4. Close a process by PID");
                Console.WriteLine("0. Exit");
                Console.WriteLine();
                Console.Write("Select an option: ");

                var selection = Console.ReadLine()?.Trim();
                switch (selection)
                {
                    case "0":
                        return;
                    case "1":
                        RunFlagAndCloseWorkflow();
                        break;
                    case "2":
                        RunList();
                        break;
                    case "3":
                        Console.Write("Process name to sample: ");
                        var name = Console.ReadLine()?.Trim();
                        if (string.IsNullOrEmpty(name))
                        {
                            Console.WriteLine("No process name entered.");
                        }
                        else
                        {
                            RunHistory(name);
                        }
                        break;
                    case "4":
                        Console.Write("PID to close: ");
                        RunClose(Console.ReadLine()?.Trim() ?? string.Empty);
                        break;
                    default:
                        Console.WriteLine("Invalid selection.");
                        break;
                }

                Console.WriteLine();
                Console.Write("Press any key to continue...");
                Console.ReadKey();
                Console.Clear();
            }
        }

        public static void Run(string[] args)
        {
            if (args.Any(a => string.Equals(a, "scan", StringComparison.OrdinalIgnoreCase)))
            {
                RunFlagAndCloseWorkflow();
                return;
            }

            if (args.Length >= 2 && string.Equals(args[0], "history", StringComparison.OrdinalIgnoreCase))
            {
                RunHistory(args[1]);
                return;
            }

            if (args.Length >= 2 && string.Equals(args[0], "close", StringComparison.OrdinalIgnoreCase))
            {
                RunClose(args[1]);
                return;
            }

            RunList();
        }

        // The main point of this component: find background processes that are both idle (not just
        // "no window" - genuinely doing nothing across a sustained sampling window) and safe to close,
        // list them without requiring the user to already know a PID, and act on a single approval - the
        // same proven sample -> flag -> confirm -> close engine Intelligent System Optimiser uses (see
        // UtilitySuite.Shared.ProcessSafety), so a process confirmed safe to flag here is held to the
        // identical bar there, including the Microsoft/Shell-infrastructure exclusion list.
        private static void RunFlagAndCloseWorkflow()
        {
            Console.WriteLine("Background Process Intelligence - scan for unnecessary background processes");
            Console.WriteLine("Sampling background (no visible window) processes for 2 minutes to distinguish idle from active ones...");
            Console.WriteLine("Core Windows/shell processes are never flagged. Processes with open child processes or a high");
            Console.WriteLine("handle count are flagged as important and confirmed one at a time.");
            Console.WriteLine();

            var samples = BackgroundProcessSampler.SampleBackgroundProcesses(TimeSpan.FromMinutes(2), TimeSpan.FromSeconds(10));
            if (samples.Count == 0)
            {
                Console.WriteLine("No background processes were found.");
                return;
            }

            var validator = new ProcessSafetyValidator();
            var decisions = samples.ToDictionary(s => s, s => validator.Validate(s));
            var eligible = samples.Where(s => decisions[s] != ProcessSafetyDecision.BlockedCoreSystem
                && decisions[s] != ProcessSafetyDecision.BlockedIoWait).ToList();

            if (eligible.Count == 0)
            {
                Console.WriteLine($"{samples.Count} background process(es) sampled - none looked idle enough to flag.");
                return;
            }

            var scorer = new HeuristicReputationScorer(new AuthenticodeSignatureVerifier());
            var reputationCache = new Dictionary<string, Reputation.Models.ReputationResult>(StringComparer.OrdinalIgnoreCase);

            Console.WriteLine($"{eligible.Count} of {samples.Count} sampled background process(es) look idle and safe to flag:");
            Console.WriteLine();

            var index = 1;
            var indexed = new List<(int Index, ProcessSample Sample)>();
            foreach (var s in eligible.OrderBy(s => s.ProcessName))
            {
                var decision = decisions[s];
                var flag = IsFlaggedImportant(decision) ? "  [will ask before closing]" : "";
                var reputation = GetCachedReputation(s, scorer, reputationCache);

                Console.WriteLine($"{index}. {s.ProcessName} (PID {s.Pid}) - {decision}{flag}");
                Console.WriteLine($"    avg CPU {s.AverageCpuPercent:0.0}%, handles {s.HandleCount}, has children: {s.HasChildren}, reputation: {reputation.Tier}");
                indexed.Add((index, s));
                index++;
            }

            Console.WriteLine();
            Console.WriteLine("Close these idle processes gracefully now? Type CLOSE to continue, or press Enter to cancel.");
            var confirmation = Console.ReadLine();
            if (!string.Equals(confirmation, "CLOSE", StringComparison.Ordinal))
            {
                Console.WriteLine("Canceled - nothing was closed.");
                return;
            }

            Console.WriteLine("If a graceful close doesn't respond in time, force-terminate it? Type FORCE to allow, anything else to only close gracefully.");
            var forceConfirmation = Console.ReadLine();
            var allowForceKill = string.Equals(forceConfirmation, "FORCE", StringComparison.Ordinal);

            var report = new ProcessReport();
            var toClose = new List<ProcessSample>();

            foreach (var (_, s) in indexed)
            {
                var decision = decisions[s];
                if (IsFlaggedImportant(decision) && !ConfirmFlaggedItem(
                    $"{s.ProcessName} (PID {s.Pid}) - {decision} [handles {s.HandleCount}, has children: {s.HasChildren}]"))
                {
                    report.Items.Add(new ProcessActionResult
                    {
                        Pid = s.Pid,
                        ProcessName = s.ProcessName,
                        SafetyDecision = decision,
                        ActionTaken = ProcessActionTaken.None,
                        Message = "Skipped: declined by user after being flagged as important."
                    });
                    continue;
                }

                toClose.Add(s);
            }

            var eligibleSet = new HashSet<ProcessSample>(eligible);
            var blocked = samples.Where(s => !eligibleSet.Contains(s));

            var executor = new ProcessCleanupExecutor(validator);
            var executed = executor.Execute(toClose.Concat(blocked), allowForceKill);
            report.Items.AddRange(executed.Items);

            PrintProcessReport(report);
        }

        private static Reputation.Models.ReputationResult GetCachedReputation(
            ProcessSample sample,
            HeuristicReputationScorer scorer,
            Dictionary<string, Reputation.Models.ReputationResult> cache)
        {
            var cacheKey = string.IsNullOrWhiteSpace(sample.ExecutablePath) ? $"\0noPath:{sample.ProcessName}" : sample.ExecutablePath;
            if (!cache.TryGetValue(cacheKey, out var reputation))
            {
                reputation = scorer.Score(new ProcessInfo
                {
                    Pid = sample.Pid,
                    Name = sample.ProcessName,
                    ExecutablePath = sample.ExecutablePath
                });
                cache[cacheKey] = reputation;
            }

            return reputation;
        }

        private static void PrintProcessReport(ProcessReport report)
        {
            Console.WriteLine();
            Console.WriteLine("Process cleanup report:");
            foreach (var item in report.Items)
            {
                Console.WriteLine($"- {item.ProcessName} (PID {item.Pid})");
                Console.WriteLine($"  Safety: {item.SafetyDecision}");
                Console.WriteLine($"  Result: {item.ActionTaken}");
                Console.WriteLine($"  Message: {item.Message}");
            }

            Console.WriteLine();
            Console.WriteLine($"Closed gracefully: {report.ClosedCount}");
            Console.WriteLine($"Killed: {report.KilledCount}");
            Console.WriteLine($"Skipped: {report.SkippedCount}");
            Console.WriteLine($"Failed: {report.FailedCount}");
        }

        private static bool IsFlaggedImportant(ProcessSafetyDecision decision) =>
            decision == ProcessSafetyDecision.WarnHasChildren || decision == ProcessSafetyDecision.WarnOpenHandles;

        private static bool ConfirmFlaggedItem(string description)
        {
            Console.WriteLine($"  Flagged as important: {description}");
            Console.Write("  Close this one anyway? (y/N): ");
            var answer = Console.ReadLine()?.Trim();
            return string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase);
        }

        // Default mode: read-only enumeration + reputation + description. Never touches any process.
        private static void RunList()
        {
            Console.WriteLine("Background Process Intelligence - process list (read-only)");
            Console.WriteLine();

            var processes = new WmiProcessEnumerator().ListProcesses();
            var scorer = new HeuristicReputationScorer(new AuthenticodeSignatureVerifier());
            var descriptionResolver = new FileVersionDescriptionResolver();

            // Many processes share the same binary (svchost.exe, RuntimeBroker.exe, dllhost.exe, conhost.exe...
            // frequently run as a dozen+ separate instances). Signature checks and version-resource reads only
            // depend on the executable path, not the running instance, so cache by path instead of repeating
            // both per process - this is most of where the "takes unusually long" time was going.
            var reputationCache = new Dictionary<string, Reputation.Models.ReputationResult>(StringComparer.OrdinalIgnoreCase);
            var descriptionCache = new Dictionary<string, Explanation.Models.ProcessDescription?>(StringComparer.OrdinalIgnoreCase);

            foreach (var process in processes.OrderBy(p => p.Name))
            {
                var cacheKey = string.IsNullOrWhiteSpace(process.ExecutablePath) ? $"\0noPath:{process.Name}" : process.ExecutablePath;

                if (!reputationCache.TryGetValue(cacheKey, out var reputation))
                {
                    reputation = scorer.Score(process);
                    reputationCache[cacheKey] = reputation;
                }

                if (!descriptionCache.TryGetValue(cacheKey, out var description))
                {
                    description = descriptionResolver.Describe(process.ExecutablePath, process.Name);
                    descriptionCache[cacheKey] = description;
                }

                Console.WriteLine($"[{reputation.Tier,-13}] PID {process.Pid,-6} {process.Name}");
                if (description?.FileDescription != null)
                {
                    Console.WriteLine($"    {description.FileDescription}");
                }
                Console.WriteLine($"    {reputation.Explanation}");
            }

            Console.WriteLine();
            Console.WriteLine($"{processes.Count} process(es). Tiers are suspicion levels, not verdicts - see README.");
            Console.WriteLine("Run with 'scan' to flag and close unnecessary ones, 'history <processName>' to sample CPU/RAM, or 'close <pid>' to end a process by hand.");
        }

        private static void RunHistory(string processName)
        {
            Console.WriteLine($"Sampling '{processName}' for 30s (every 2s)...");
            var sampler = new PerformanceCounterSampler();
            var samples = sampler.Sample(processName, intervalSeconds: 2, durationSeconds: 30);

            if (samples.Count == 0)
            {
                Console.WriteLine("No samples collected - is a process with that name running?");
                return;
            }

            foreach (var sample in samples)
            {
                Console.WriteLine($"  {sample.TimestampUtc:HH:mm:ss}  CPU {sample.CpuPercent,6:F1}%   WorkingSet {sample.WorkingSetBytes / 1024 / 1024,6} MB");
            }
        }

        // Confirmation-gated, graceful-first: mirrors the System Optimizer's ProcessManagement safety model
        // (WM_CLOSE before TerminateProcess) via the shared GracefulProcessTerminator. A reputation tier alone
        // is never sufficient to force-kill - the user must explicitly confirm, twice, for a forced kill.
        private static void RunClose(string pidText)
        {
            if (!int.TryParse(pidText, out var pid))
            {
                Console.WriteLine("Usage: close <pid>");
                return;
            }

            System.Diagnostics.Process process;
            try
            {
                process = System.Diagnostics.Process.GetProcessById(pid);
            }
            catch (ArgumentException)
            {
                Console.WriteLine($"No running process with PID {pid}.");
                return;
            }

            var protection = SystemProcessGuard.Check(process);
            if (protection != ProtectionReason.None)
            {
                Console.WriteLine($"{process.ProcessName} is protected ({protection}) and can't be closed from here.");
                return;
            }

            Console.WriteLine($"About to close PID {pid} ({process.ProcessName}). Graceful close is tried first.");
            Console.WriteLine("If it doesn't respond, force-termination requires separate confirmation below.");
            Console.WriteLine("Type CLOSE to proceed:");
            if (!string.Equals(Console.ReadLine(), "CLOSE", StringComparison.Ordinal))
            {
                Console.WriteLine("Canceled.");
                return;
            }

            var firstAttempt = GracefulProcessTerminator.Close(pid, process.ProcessName, allowForceKill: false);
            Console.WriteLine($"  {firstAttempt.Outcome}: {firstAttempt.Message}");

            if (firstAttempt.Outcome != ProcessCloseOutcome.LeftRunning) return;

            Console.WriteLine("Graceful close didn't work. Type FORCE to force-terminate, or anything else to leave it running:");
            if (!string.Equals(Console.ReadLine(), "FORCE", StringComparison.Ordinal))
            {
                Console.WriteLine("Left running.");
                return;
            }

            var forced = GracefulProcessTerminator.Close(pid, process.ProcessName, allowForceKill: true);
            Console.WriteLine($"  {forced.Outcome}: {forced.Message}");
        }
    }
}
