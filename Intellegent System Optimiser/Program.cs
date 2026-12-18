using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IntellegentSystemOptimiser.Cleanup.Execution;
using IntellegentSystemOptimiser.Cleanup.Models;
using IntellegentSystemOptimiser.Cleanup.Validation;
using IntellegentSystemOptimiser.Common;
using IntellegentSystemOptimiser.Debloat.Execution;
using IntellegentSystemOptimiser.Debloat.Models;
using IntellegentSystemOptimiser.Debloat.Validation;
using IntellegentSystemOptimiser.Enumerators;
using UtilitySuite.Shared.ProcessSafety;
using UtilitySuite.Shared.ProcessSafety.Models;
using IntellegentSystemOptimiser.Repair;
using IntellegentSystemOptimiser.Safety;
using IntellegentSystemOptimiser.Startup.Execution;
using IntellegentSystemOptimiser.Startup.Models;
using IntellegentSystemOptimiser.Startup.Validation;

namespace IntellegentSystemOptimiser
{
    public class Program
    {
        public static Task Main(string[] args)
        {
            // Launched directly with no arguments (double-clicked, or run from a shortcut) - ask what
            // to do instead of silently falling through to the read-only discovery dump below. Explicit
            // arguments (e.g. "cleanup") still run that single workflow directly, for scripting/automation
            // and for the UtilitySuite menu, which dispatches here with a specific action per selection.
            if (args.Length == 0)
            {
                return RunInteractiveMenuAsync();
            }

            return RunAsync(args);
        }

        public static async Task RunInteractiveMenuAsync()
        {
            while (true)
            {
                Console.WriteLine("Intelligent System Optimiser");
                Console.WriteLine("=============================");
                Console.WriteLine("1. Discovery only (read-only, no changes made)");
                Console.WriteLine("2. Clean up junk files");
                Console.WriteLine("3. Remove bundled/bloat apps");
                Console.WriteLine("4. Manage startup programs");
                Console.WriteLine("5. Close idle background processes");
                Console.WriteLine("6. Windows repair (DISM / SFC)");
                Console.WriteLine("0. Exit");
                Console.WriteLine();
                Console.WriteLine("Cleanup, debloat, startup, and process actions ask for confirmation before");
                Console.WriteLine("changing anything, and ask again - one item at a time - for anything flagged");
                Console.WriteLine("as important.");
                Console.WriteLine();
                Console.Write("Select an option: ");

                var selection = Console.ReadLine()?.Trim();

                string[] args;
                switch (selection)
                {
                    case "0":
                        return;
                    case "1":
                        args = Array.Empty<string>();
                        break;
                    case "2":
                        args = new[] { "cleanup" };
                        break;
                    case "3":
                        args = new[] { "debloat" };
                        break;
                    case "4":
                        args = new[] { "startup" };
                        break;
                    case "5":
                        args = new[] { "process" };
                        break;
                    case "6":
                        args = new[] { "repair" };
                        break;
                    default:
                        Console.WriteLine("Invalid selection.");
                        Pause();
                        continue;
                }

                await RunAsync(args);
                Console.Clear();
            }
        }

        public static async Task RunAsync(string[] args)
        {
            if (args.Any(a => string.Equals(a, "repair", StringComparison.OrdinalIgnoreCase)))
            {
                await RunRepairWorkflowAsync();
                return;
            }

            if (args.Any(a => string.Equals(a, "cleanup", StringComparison.OrdinalIgnoreCase)))
            {
                await RunCleanupWorkflowAsync();
                return;
            }

            if (args.Any(a => string.Equals(a, "debloat", StringComparison.OrdinalIgnoreCase)))
            {
                await RunDebloatWorkflowAsync();
                return;
            }

            if (args.Any(a => string.Equals(a, "startup", StringComparison.OrdinalIgnoreCase)))
            {
                await RunStartupWorkflowAsync();
                return;
            }

            if (args.Any(a => string.Equals(a, "process", StringComparison.OrdinalIgnoreCase)))
            {
                await RunProcessWorkflowAsync();
                return;
            }

            Console.WriteLine("Intelligent System Optimiser - Read-only discovery mode");
            Console.WriteLine();

            try
            {
                var features = FeatureEnumerator.ListOptionalFeatures();
                var junk = JunkFileEnumerator.FindJunkFiles();
                var duplicates = DuplicateFileEnumerator.FindDuplicateFiles();
                var emptyFolders = EmptyFolderEnumerator.FindEmptyFolders();
                var startups = StartupEnumerator.ListStartupEntries();
                var background = BackgroundAppEnumerator.ListBackgroundApps();

                Console.WriteLine("1. Unnecessary Windows Features (Optional Features):");
                if (features.Count == 0) Console.WriteLine("  (no items found or requires elevated permissions)");
                foreach (var f in features)
                    Console.WriteLine("  - " + f);

                Console.WriteLine();
                Console.WriteLine("2. Accumulated Junk Files (temp/old/large):");
                if (junk.Count == 0) Console.WriteLine("  (no items found)");
                foreach (var j in junk)
                    Console.WriteLine($"  - {j.Path} (Size: {j.SizeHuman}, LastModified: {j.LastModified})");

                Console.WriteLine();
                Console.WriteLine("2b. Duplicate Files (exact copies, oldest kept):");
                if (duplicates.Count == 0) Console.WriteLine("  (no items found)");
                foreach (var d in duplicates)
                    Console.WriteLine($"  - {d.Path} (Size: {d.SizeHuman}, duplicate of {d.OriginalPath})");

                Console.WriteLine();
                Console.WriteLine("2c. Empty Folders:");
                if (emptyFolders.Count == 0) Console.WriteLine("  (no items found)");
                foreach (var e in emptyFolders)
                    Console.WriteLine($"  - {e.Path}");

                Console.WriteLine();
                Console.WriteLine("3. Startup Apps:");
                if (startups.Count == 0) Console.WriteLine("  (no startup entries found)");
                foreach (var s in startups)
                    Console.WriteLine($"  - {s}");

                Console.WriteLine();
                Console.WriteLine("4. Background Apps / Running Processes (non-system):");
                if (background.Count == 0) Console.WriteLine("  (no background processes found)");
                foreach (var p in background)
                    Console.WriteLine($"  - {p}");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error during discovery: " + ex.Message);
            }

            Console.WriteLine();
            Console.WriteLine("Press any key to exit.");
            Console.ReadKey();
        }

        private static async Task RunRepairWorkflowAsync()
        {
            Console.WriteLine("Intelligent System Optimiser - Windows repair workflow");
            Console.WriteLine("This workflow is report-focused and requires elevated permissions.");
            Console.WriteLine("It runs DISM ScanHealth/RestoreHealth and SFC /scannow, which can take a long time.");
            Console.WriteLine();
            Console.WriteLine("Proceed now? Type REPAIR to continue.");
            var confirmation = Console.ReadLine();
            if (!string.Equals(confirmation, "REPAIR", StringComparison.Ordinal))
            {
                Console.WriteLine("Repair canceled.");
                Pause();
                return;
            }

            new RestorePointService().TryCreateRestorePoint("Intelligent System Optimiser - before system repair");

            var workflow = new WindowsRepairWorkflowService(
                new CbsLogParser(),
                new WindowsRepairWorkflowOptions
                {
                    CbsLogPath = @"C:\Windows\Logs\CBS\CBS.log"
                });

            var report = await workflow.RunAsync();
            PrintRepairReport(report);

            Console.WriteLine();
            Console.WriteLine("Press any key to exit.");
            Console.ReadKey();
        }

        private static void PrintRepairReport(RepairWorkflowReport report)
        {
            foreach (var phase in report.Phases)
            {
                Console.WriteLine($"{phase.Phase}: {(phase.Succeeded ? "Completed" : "Failed")}");
                Console.WriteLine($"  Command: {phase.CommandLine}");
                Console.WriteLine($"  Exit code: {(phase.ExitCode.HasValue ? phase.ExitCode.Value.ToString() : "n/a")}");
                Console.WriteLine($"  Duration: {phase.Duration}");

                var repaired = phase.Findings.Where(f => f.Category == RepairFindingCategory.Repaired).ToList();
                var broken = phase.Findings.Where(f => f.Category == RepairFindingCategory.StillBroken).ToList();

                if (repaired.Count == 0 && broken.Count == 0)
                {
                    Console.WriteLine("  CBS.log: no repair evidence found for this phase.");
                }
                else
                {
                    if (repaired.Count > 0)
                    {
                        Console.WriteLine("  Repaired items:");
                        foreach (var item in repaired)
                        {
                            Console.WriteLine($"    - {FormatFinding(item)}");
                        }
                    }

                    if (broken.Count > 0)
                    {
                        Console.WriteLine("  Still broken:");
                        foreach (var item in broken)
                        {
                            Console.WriteLine($"    - {FormatFinding(item)}");
                        }
                    }
                }

                Console.WriteLine();
            }

            var allBroken = report.AllFindings.Where(f => f.Category == RepairFindingCategory.StillBroken).ToList();
            if (allBroken.Count > 0)
            {
                Console.WriteLine("Items that still need attention:");
                foreach (var item in allBroken)
                {
                    Console.WriteLine($"  - {FormatFinding(item)}");
                }
            }
            else
            {
                Console.WriteLine("No still-broken items were reported by CBS.log.");
            }
        }

        private static string FormatFinding(RepairFinding finding)
        {
            if (!string.IsNullOrWhiteSpace(finding.FilePath))
            {
                return $"{finding.FilePath} :: {finding.Message}";
            }

            return finding.Message;
        }

        private readonly record struct CleanupCandidate(string Path, string Description, bool Important);

        private static async Task RunCleanupWorkflowAsync()
        {
            Console.WriteLine("Intelligent System Optimiser - Safe junk cleanup");
            Console.WriteLine("Only files/folders in approved junk locations will be deleted.");
            Console.WriteLine("Temporary files are deleted; anything from Downloads goes to the Recycle Bin. Files in use are skipped.");
            Console.WriteLine("Large, recently modified, or document/media files are flagged as important and confirmed one at a time.");
            Console.WriteLine("Duplicate files keep the oldest copy automatically; empty folders outside Temp are flagged for confirmation.");
            Console.WriteLine();

            var junkFiles = JunkFileEnumerator.FindJunkFiles();
            var duplicateFiles = DuplicateFileEnumerator.FindDuplicateFiles();
            var emptyFolders = EmptyFolderEnumerator.FindEmptyFolders();

            var candidates = new List<CleanupCandidate>();
            candidates.AddRange(junkFiles.Select(f => new CleanupCandidate(
                f.Path,
                $"{f.Path} (Size: {f.SizeHuman}, LastModified: {f.LastModified:yyyy-MM-dd})",
                IsFlaggedImportant(f))));
            candidates.AddRange(duplicateFiles.Select(d => new CleanupCandidate(
                d.Path,
                $"{d.Path} (duplicate of {d.OriginalPath}, Size: {d.SizeHuman})",
                IsFlaggedImportant(d))));
            candidates.AddRange(emptyFolders.Select(e => new CleanupCandidate(
                e.Path,
                $"{e.Path} (empty folder)",
                IsFlaggedImportant(e))));

            // The same path can legitimately turn up from more than one source (e.g. a temp file that's
            // both stale junk and a duplicate) - collapse those into one candidate so it's only ever
            // confirmed and deleted once.
            candidates = candidates
                .GroupBy(c => c.Path, StringComparer.OrdinalIgnoreCase)
                .Select(g => new CleanupCandidate(g.Key, g.First().Description, g.Any(c => c.Important)))
                .ToList();

            if (candidates.Count == 0)
            {
                Console.WriteLine("No junk files, duplicates, or empty folders were found.");
                Pause();
                return;
            }

            var validator = new CleanupSafetyValidator(CleanupFolders.All());
            var executor = new CleanupExecutor(validator);

            var approvedCandidates = candidates.Where(c => validator.Validate(c.Path) == CleanupSafetyDecision.Approved).ToList();

            Console.WriteLine($"Found {candidates.Count} candidates ({junkFiles.Count} junk files, {duplicateFiles.Count} duplicate files, " +
                $"{emptyFolders.Count} empty folders) - {approvedCandidates.Count} pass safety checks and are eligible.");
            if (approvedCandidates.Count == 0)
            {
                Console.WriteLine("Nothing passed safety checks. Nothing to do.");
                Pause();
                return;
            }

            Console.WriteLine("Approve cleanup now? Type DELETE to continue.");
            var confirmation = Console.ReadLine();
            if (!string.Equals(confirmation, "DELETE", StringComparison.Ordinal))
            {
                Console.WriteLine("Cleanup canceled.");
                Pause();
                return;
            }

            new RestorePointService().TryCreateRestorePoint("Intelligent System Optimiser - before junk cleanup");

            var report = new CleanupReport();
            var pathsToDelete = new List<string>();

            foreach (var candidate in approvedCandidates)
            {
                if (candidate.Important && !ConfirmFlaggedItem(candidate.Description))
                {
                    report.Items.Add(new CleanupItemResult
                    {
                        Path = candidate.Path,
                        SafetyDecision = CleanupSafetyDecision.Approved,
                        Disposition = CleanupDisposition.Skipped,
                        Message = "Skipped: declined by user after being flagged as important."
                    });
                    continue;
                }

                pathsToDelete.Add(candidate.Path);
            }

            // Anything that failed the validator is still routed through the executor so the report
            // still explains exactly why (BlockedProtectedPath, BlockedOutsideScope, etc.) - unchanged.
            var approvedPathSet = new HashSet<string>(approvedCandidates.Select(c => c.Path), StringComparer.OrdinalIgnoreCase);
            var unapprovedPaths = candidates.Select(c => c.Path).Where(p => !approvedPathSet.Contains(p));

            var executed = executor.Execute(pathsToDelete.Concat(unapprovedPaths));
            report.Items.AddRange(executed.Items);

            PrintCleanupReport(report);

            Console.WriteLine();
            Console.WriteLine("Press any key to exit.");
            Console.ReadKey();
            await Task.CompletedTask;
        }


        private static void PrintCleanupReport(CleanupReport report)
        {
            Console.WriteLine();
            Console.WriteLine("Cleanup report:");
            foreach (var item in report.Items)
            {
                Console.WriteLine($"- {item.Path}");
                Console.WriteLine($"  Safety: {item.SafetyDecision}");
                Console.WriteLine($"  Result: {item.Disposition}" +
                    (item.Disposition == CleanupDisposition.Deleted ? $" ({FileSizeFormat.Human(item.Size)})" : string.Empty));
                Console.WriteLine($"  Message: {item.Message}");
            }

            Console.WriteLine();
            Console.WriteLine($"Deleted: {report.DeletedCount}");
            Console.WriteLine($"Moved to the Recycle Bin: {report.RecycledCount}");
            Console.WriteLine($"Skipped: {report.SkippedCount}");
            Console.WriteLine($"Failed: {report.FailedCount}");
            Console.WriteLine($"Space freed: {FileSizeFormat.Human(report.BytesFreed)}");
        }

        private static async Task RunDebloatWorkflowAsync()
        {
            Console.WriteLine("Intelligent System Optimiser - Appx/UWP debloat");
            Console.WriteLine("Only packages on the known-bloat allow list will be removed.");
            Console.WriteLine("Packages people commonly use on purpose (Teams, Skype, Office Hub, etc.) are flagged as important and confirmed one at a time.");
            Console.WriteLine();

            var packages = AppxPackageEnumerator.ListInstalledPackages();
            if (packages.Count == 0)
            {
                Console.WriteLine("No Appx packages were found.");
                Pause();
                return;
            }

            var validator = new DebloatSafetyValidator();
            var approved = packages.Where(p => validator.Validate(p) == DebloatSafetyDecision.Approved).ToList();

            Console.WriteLine($"Found {packages.Count} packages ({approved.Count} recognized as safe to remove, the rest will be left alone).");
            if (approved.Count == 0)
            {
                Console.WriteLine("Nothing on the known-bloat allow list was found. Nothing to do.");
                Pause();
                return;
            }

            foreach (var p in approved)
                Console.WriteLine($"  - {p.Name}{(IsFlaggedImportant(p) ? "  [will ask before removing]" : "")}");

            Console.WriteLine();
            Console.WriteLine("Approve removal now? Type REMOVE to continue.");
            var confirmation = Console.ReadLine();
            if (!string.Equals(confirmation, "REMOVE", StringComparison.Ordinal))
            {
                Console.WriteLine("Debloat canceled.");
                Pause();
                return;
            }

            new RestorePointService().TryCreateRestorePoint("Intelligent System Optimiser - before Appx debloat");

            var report = new DebloatReport();
            var toRemove = new List<AppxPackageInfo>();

            foreach (var package in approved)
            {
                if (IsFlaggedImportant(package) && !ConfirmFlaggedItem($"{package.Name} ({package.PackageFullName})"))
                {
                    report.Items.Add(new DebloatItemResult
                    {
                        Name = package.Name,
                        PackageFullName = package.PackageFullName,
                        SafetyDecision = DebloatSafetyDecision.Approved,
                        Disposition = DebloatDisposition.Skipped,
                        Message = "Skipped: declined by user after being flagged as important."
                    });
                    continue;
                }

                toRemove.Add(package);
            }

            var approvedSet = new HashSet<AppxPackageInfo>(approved);
            var unapprovedPackages = packages.Where(p => !approvedSet.Contains(p));

            var executor = new DebloatExecutor(validator, new BackupService());
            var executed = executor.Execute(toRemove.Concat(unapprovedPackages));
            report.Items.AddRange(executed.Items);

            PrintDebloatReport(report);

            Console.WriteLine();
            Console.WriteLine("Press any key to exit.");
            Console.ReadKey();
            await Task.CompletedTask;
        }

        private static void PrintDebloatReport(DebloatReport report)
        {
            Console.WriteLine();
            Console.WriteLine("Debloat report:");
            foreach (var item in report.Items)
            {
                Console.WriteLine($"- {item.Name}");
                Console.WriteLine($"  Safety: {item.SafetyDecision}");
                Console.WriteLine($"  Result: {item.Disposition}");
                Console.WriteLine($"  Message: {item.Message}");
            }

            Console.WriteLine();
            Console.WriteLine($"Removed: {report.RemovedCount}");
            Console.WriteLine($"Skipped: {report.SkippedCount}");
            Console.WriteLine($"Failed: {report.FailedCount}");
        }

        private static async Task RunStartupWorkflowAsync()
        {
            Console.WriteLine("Intelligent System Optimiser - Startup app management");
            Console.WriteLine("Entries are disabled (never deleted) and backed up first so they can be restored.");
            Console.WriteLine("Registry Run entries and Startup folder shortcuts come from third-party apps rather than a curated list, so each one is flagged as important and confirmed individually.");
            Console.WriteLine();

            var candidates = new List<StartupCandidate>();
            candidates.AddRange(StartupEnumerator.ListStartupCandidates().Where(c => c.IsEnabled));
            candidates.AddRange(ServiceEnumerator.ListAutoStartServices().Select(ToStartupCandidate));
            candidates.AddRange(ScheduledTaskEnumerator.ListBootOrLogonTasks().Select(ToStartupCandidate));

            if (candidates.Count == 0)
            {
                Console.WriteLine("No startup entries were found.");
                Pause();
                return;
            }

            var validator = new StartupSafetyValidator();
            var approved = candidates.Where(c => validator.Validate(c) == StartupSafetyDecision.Approved).ToList();

            Console.WriteLine($"Found {candidates.Count} startup entries across Run keys, the Startup folder, services, and scheduled tasks.");
            Console.WriteLine($"{approved.Count} are eligible to disable; {candidates.Count - approved.Count} are protected core-OS entries and will be left alone.");
            foreach (var c in approved)
                Console.WriteLine($"  - [{c.Source}] {c.DisplayName}{(IsFlaggedImportant(c) ? "  [will ask before disabling]" : "")}");

            if (approved.Count == 0)
            {
                Console.WriteLine("Nothing eligible to disable was found.");
                Pause();
                return;
            }

            Console.WriteLine();
            Console.WriteLine("Approve disabling these now? Type DISABLE to continue.");
            var confirmation = Console.ReadLine();
            if (!string.Equals(confirmation, "DISABLE", StringComparison.Ordinal))
            {
                Console.WriteLine("Startup cleanup canceled.");
                Pause();
                return;
            }

            var report = new StartupReport();
            var toDisable = new List<StartupCandidate>();

            foreach (var candidate in approved)
            {
                var label = string.IsNullOrWhiteSpace(candidate.CommandOrTarget)
                    ? $"[{candidate.Source}] {candidate.DisplayName}"
                    : $"[{candidate.Source}] {candidate.DisplayName} -> {candidate.CommandOrTarget}";

                if (IsFlaggedImportant(candidate) && !ConfirmFlaggedItem(label))
                {
                    report.Items.Add(new StartupItemResult
                    {
                        Source = candidate.Source,
                        Identifier = candidate.Identifier,
                        DisplayName = candidate.DisplayName,
                        SafetyDecision = StartupSafetyDecision.Approved,
                        Disposition = StartupDisposition.Skipped,
                        Message = "Skipped: declined by user after being flagged as important."
                    });
                    continue;
                }

                toDisable.Add(candidate);
            }

            var approvedSet = new HashSet<StartupCandidate>(approved);
            var unapprovedCandidates = candidates.Where(c => !approvedSet.Contains(c));

            var executor = new StartupExecutor(validator, new BackupService());
            var executed = executor.Execute(toDisable.Concat(unapprovedCandidates));
            report.Items.AddRange(executed.Items);

            PrintStartupReport(report);

            Console.WriteLine();
            Console.WriteLine("Press any key to exit.");
            Console.ReadKey();
            await Task.CompletedTask;
        }

        private static StartupCandidate ToStartupCandidate(ServiceInfo s) => new StartupCandidate
        {
            Source = StartupSource.Service,
            Identifier = s.Name,
            DisplayName = string.IsNullOrWhiteSpace(s.DisplayName) ? s.Name : s.DisplayName
        };

        private static StartupCandidate ToStartupCandidate(ScheduledTaskInfo t) => new StartupCandidate
        {
            Source = StartupSource.ScheduledTask,
            Identifier = t.FullPath,
            DisplayName = t.TaskName
        };

        private static void PrintStartupReport(StartupReport report)
        {
            Console.WriteLine();
            Console.WriteLine("Startup report:");
            foreach (var item in report.Items)
            {
                Console.WriteLine($"- [{item.Source}] {item.DisplayName}");
                Console.WriteLine($"  Safety: {item.SafetyDecision}");
                Console.WriteLine($"  Result: {item.Disposition}");
                Console.WriteLine($"  Message: {item.Message}");
            }

            Console.WriteLine();
            Console.WriteLine($"Disabled: {report.DisabledCount}");
            Console.WriteLine($"Skipped: {report.SkippedCount}");
            Console.WriteLine($"Failed: {report.FailedCount}");
        }

        private static async Task RunProcessWorkflowAsync()
        {
            Console.WriteLine("Intelligent System Optimiser - Idle background process cleanup");
            Console.WriteLine("Sampling background processes for 2 minutes to distinguish idle from active ones...");
            Console.WriteLine("Processes with open child processes or a high handle count are flagged as important and confirmed one at a time.");
            Console.WriteLine();

            var samples = BackgroundAppEnumerator.SampleBackgroundProcesses(TimeSpan.FromMinutes(2), TimeSpan.FromSeconds(10));
            if (samples.Count == 0)
            {
                Console.WriteLine("No background processes were found.");
                Pause();
                return;
            }

            var validator = new ProcessSafetyValidator();
            var decisions = samples.ToDictionary(s => s, s => validator.Validate(s));
            var eligible = samples.Where(s => decisions[s] != ProcessSafetyDecision.BlockedCoreSystem
                && decisions[s] != ProcessSafetyDecision.BlockedIoWait).ToList();

            foreach (var s in samples)
            {
                var decision = decisions[s];
                var flag = IsFlaggedImportant(decision) ? "  [will ask before closing]" : "";
                Console.WriteLine($"  - {s.ProcessName} (PID {s.Pid}): {decision}{flag} [avg CPU {s.AverageCpuPercent:0.0}%, handles {s.HandleCount}, has children: {s.HasChildren}]");
            }

            if (eligible.Count == 0)
            {
                Console.WriteLine();
                Console.WriteLine("Nothing looked idle enough to close.");
                Pause();
                return;
            }

            Console.WriteLine();
            Console.WriteLine("Close eligible idle processes gracefully now? Type CLOSE to continue.");
            var confirmation = Console.ReadLine();
            if (!string.Equals(confirmation, "CLOSE", StringComparison.Ordinal))
            {
                Console.WriteLine("Process cleanup canceled.");
                Pause();
                return;
            }

            Console.WriteLine("If a graceful close doesn't respond in time, force-terminate it? Type FORCE to allow, anything else to only close gracefully.");
            var forceConfirmation = Console.ReadLine();
            var allowForceKill = string.Equals(forceConfirmation, "FORCE", StringComparison.Ordinal);

            var report = new ProcessReport();
            var toClose = new List<ProcessSample>();

            foreach (var s in eligible)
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

            Console.WriteLine();
            Console.WriteLine("Press any key to exit.");
            Console.ReadKey();
            await Task.CompletedTask;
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

        // ---------------------------------------------------------------
        // "Flagged as important" confirmation support.
        //
        // Cleanup/Debloat/Startup/Process all approve a batch of items up front with a single typed
        // confirmation (DELETE/REMOVE/DISABLE/CLOSE), then act on every approved item automatically.
        // That's fine for routine, low-risk items, but some approved items are more likely to be
        // something the user actually cares about: a large or recently touched file, an app people
        // commonly use on purpose, a third-party startup entry that isn't from a curated allow list,
        // or a process with open handles/child processes. Those get flagged and asked about one at a
        // time, mirroring the existing Warn*/typed-keyword confirmation patterns already used elsewhere.
        // ---------------------------------------------------------------

        private static readonly HashSet<string> ValuableFileExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf", ".txt", ".rtf", ".odt",
            ".zip", ".rar", ".7z", ".jpg", ".jpeg", ".png", ".gif", ".heic", ".raw",
            ".mp4", ".mov", ".mkv", ".avi", ".mp3", ".wav", ".flac", ".psd", ".ai",
            ".sql", ".db", ".bak", ".iso", ".vhd", ".vhdx", ".vmdk",
            ".sln", ".csproj", ".cs", ".py", ".js", ".ts"
        };

        private static readonly string[] TempRoots =
        {
            NormalizeDirectoryPath(Path.GetTempPath()),
            NormalizeDirectoryPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"))
        };

        private static string NormalizeDirectoryPath(string path) =>
            Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        private static bool IsFlaggedImportant(JunkFileInfo file)
        {
            const long ImportantSizeBytes = 500L * 1024 * 1024; // 500 MB

            if (file.Size > ImportantSizeBytes) return true;

            // Fresh, small churn inside a temp root is normal and expected, not a sign the file is
            // valuable - only the "recently modified" and "useful extension" heuristics below (which
            // exist to protect things like Downloads) would otherwise flood the user with a
            // confirmation for every single piece of ordinary temp junk.
            var fullPath = Path.GetFullPath(file.Path);
            if (TempRoots.Any(root => fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            var recentCutoff = DateTime.Now.AddDays(-3);
            if (file.LastModified >= recentCutoff) return true;

            var extension = Path.GetExtension(file.Path);
            return !string.IsNullOrEmpty(extension) && ValuableFileExtensions.Contains(extension);
        }

        private static bool IsFlaggedImportant(EmptyFolderInfo folder)
        {
            // An empty folder inside a temp root is routine churn, safe to remove automatically. An
            // empty folder in Downloads might be something the user is about to use, so ask first.
            var fullPath = Path.GetFullPath(folder.Path);
            return !TempRoots.Any(root => fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsFlaggedImportant(DuplicateFileInfo duplicate)
        {
            const long ImportantSizeBytes = 500L * 1024 * 1024; // 500 MB

            // Content is preserved in the kept original (verified byte-identical via hash), so the
            // usual recency/extension value heuristics don't apply - only an unusually large duplicate
            // still gets a confirmation, as a sanity check.
            return duplicate.Size > ImportantSizeBytes;
        }

        private static readonly HashSet<string> ImportantBloatPackageNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "MicrosoftTeams", "Microsoft.549981C3F5F10", "Microsoft.SkypeApp", "Microsoft.Todos",
            "Microsoft.Wallet", "Microsoft.MicrosoftOfficeHub", "Clipchamp.Clipchamp",
            "Microsoft.GamingApp", "Microsoft.PowerAutomateDesktop"
        };

        private static bool IsFlaggedImportant(AppxPackageInfo package) =>
            ImportantBloatPackageNames.Contains(package.Name);

        private static bool IsFlaggedImportant(StartupCandidate candidate) =>
            candidate.Source != StartupSource.Service; // services come from a curated list; nothing else does

        private static bool IsFlaggedImportant(ProcessSafetyDecision decision) =>
            decision == ProcessSafetyDecision.WarnHasChildren || decision == ProcessSafetyDecision.WarnOpenHandles;

        private static bool ConfirmFlaggedItem(string description)
        {
            Console.WriteLine();
            Console.WriteLine($"FLAGGED AS IMPORTANT: {description}");
            Console.Write("Proceed with this one item? Type y to confirm, anything else to skip it: ");
            var answer = Console.ReadLine()?.Trim();
            return string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase)
                || string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase);
        }

        private static void Pause()
        {
            Console.WriteLine();
            Console.Write("Press any key to continue...");
            Console.ReadKey();
        }
    }
}
