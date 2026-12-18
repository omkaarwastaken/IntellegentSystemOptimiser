using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using UtilitySuite.Shared.ProcessSafety.Models;

namespace UtilitySuite.Shared.ProcessSafety
{
    // Finds apps that are running without being used: no window open, not part of Windows, and (after watching
    // them for a while) not doing anything. A single snapshot can't tell idle from "between two bursts", which
    // is why this samples over time. Shared by every feature that offers to close background apps, so they can
    // never disagree about what's safe.
    public static class BackgroundProcessSampler
    {
        public static List<Process> GetCandidateProcesses()
        {
            var all = Process.GetProcesses();
            var inUse = FindProcessesInUse(all);

            var candidates = new List<Process>();
            foreach (var process in all)
            {
                try
                {
                    if (inUse.Contains(process.Id)) continue;
                    if (SystemProcessGuard.Check(process) != ProtectionReason.None) continue;
                    candidates.Add(process);
                }
                catch
                {
                    // Exited or refused access - not a candidate.
                }
            }

            return candidates;
        }

        public static List<ProcessSample> SampleBackgroundProcesses(TimeSpan duration, TimeSpan interval)
        {
            var initial = new List<(Process Process, TimeSpan Cpu, long WorkingSet, DateTime Started)>();
            foreach (var process in GetCandidateProcesses())
            {
                try
                {
                    initial.Add((process, process.TotalProcessorTime, process.WorkingSet64, process.StartTime.ToUniversalTime()));
                }
                catch
                {
                    // Can't measure it, so can't say it's idle - leave it out.
                }
            }

            var step = interval > TimeSpan.Zero ? interval : TimeSpan.FromSeconds(5);
            for (var elapsed = TimeSpan.Zero; elapsed < duration; elapsed += step)
            {
                Thread.Sleep(step);
            }

            // Look again: the user may have opened one of these while we were watching.
            var inUse = FindProcessesInUse(Process.GetProcesses());
            var hosting = FindProcessesHostingOtherPrograms();

            var samples = new List<ProcessSample>();
            foreach (var (process, startCpu, startWorkingSet, started) in initial)
            {
                try
                {
                    process.Refresh();
                    if (process.HasExited || inUse.Contains(process.Id)) continue;

                    var cpuMs = (process.TotalProcessorTime - startCpu).TotalMilliseconds;
                    var availableMs = Math.Max(duration.TotalMilliseconds, 1) * Math.Max(Environment.ProcessorCount, 1);

                    samples.Add(new ProcessSample
                    {
                        Pid = process.Id,
                        ProcessName = process.ProcessName,
                        ExecutablePath = ProcessQuery.GetPath(process.Id),
                        StartedUtc = started,
                        AverageCpuPercent = cpuMs / availableMs * 100.0,
                        WorkingSetBytes = process.WorkingSet64,
                        WorkingSetDeltaBytes = process.WorkingSet64 - startWorkingSet,
                        HandleCount = process.HandleCount,
                        HasChildren = hosting.Contains(process.Id),
                        SampledOverDuration = duration
                    });
                }
                catch
                {
                    // Exited while we were watching, or refused access.
                }
            }

            return samples;
        }

        // A browser is dozens of processes but only one has the window; closing the others would close the
        // user's tabs. So "in use" covers the program with the window, every other copy of that same program,
        // and everything it started or was started by.
        private static HashSet<int> FindProcessesInUse(Process[] all)
        {
            var names = new Dictionary<int, string>();
            foreach (var process in all)
            {
                try { names[process.Id] = process.ProcessName; } catch { }
            }

            // Explorer is the ancestor of everything the user starts, so it (and the rest of the Windows shell)
            // can't count as "the app with the window" or nothing would ever be considered unused.
            bool IsShell(int id) => !names.TryGetValue(id, out var name) || CoreSystemProcessNames.Names.Contains(name);

            var withWindows = OpenWindows.GetProcessIds().Where(id => !IsShell(id)).ToHashSet();
            withWindows.Add(Environment.ProcessId);

            var parents = ProcessQuery.GetParents();
            var inUse = new HashSet<int>(withWindows);

            foreach (var id in withWindows)
            {
                var current = id;
                while (parents.TryGetValue(current, out var parent) && !IsShell(parent) && inUse.Add(parent))
                {
                    current = parent;
                }
            }

            var children = parents.ToLookup(pair => pair.Value, pair => pair.Key);
            var queue = new Queue<int>(inUse);
            while (queue.Count > 0)
            {
                foreach (var child in children[queue.Dequeue()])
                {
                    if (inUse.Add(child)) queue.Enqueue(child);
                }
            }

            var openPaths = withWindows
                .Select(ProcessQuery.GetPath)
                .Where(path => path != null)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var id in names.Keys)
            {
                if (openPaths.Contains(ProcessQuery.GetPath(id))) inUse.Add(id);
            }

            return inUse;
        }

        // Programs that have started a *different* program, which may still depend on them. (An app made of
        // several copies of itself doesn't count - those are all the same app.)
        private static HashSet<int> FindProcessesHostingOtherPrograms()
        {
            var hosting = new HashSet<int>();
            foreach (var (child, parent) in ProcessQuery.GetParents())
            {
                if (parent <= 4) continue;

                var parentPath = ProcessQuery.GetPath(parent);
                if (parentPath == null || !string.Equals(parentPath, ProcessQuery.GetPath(child), StringComparison.OrdinalIgnoreCase))
                {
                    hosting.Add(parent);
                }
            }

            return hosting;
        }
    }
}