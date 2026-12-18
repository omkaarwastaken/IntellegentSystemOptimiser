using System;
using System.Collections.Generic;
using System.Linq;
using UtilitySuite.Shared.ProcessSafety;
using UtilitySuite.Shared.ProcessSafety.Models;

namespace IntellegentSystemOptimiser.Enumerators
{
    // Thin wrapper over the shared sampler (see UtilitySuite.Shared.ProcessSafety.BackgroundProcessSampler) -
    // Background Process Intelligence uses the exact same implementation for its own "flag and close"
    // workflow, so a gap found in one (e.g. a core-process exclusion) is fixed for both at once.
    public static class BackgroundAppEnumerator
    {
        // Lists running processes that likely run in background (no main window) and are not clearly system processes
        public static List<string> ListBackgroundApps()
        {
            var results = new List<string>();
            try
            {
                foreach (var p in BackgroundProcessSampler.GetCandidateProcesses())
                {
                    try
                    {
                        var name = p.ProcessName;
                        string entry;
                        try
                        {
                            var path = p.MainModule?.FileName;
                            entry = path != null ? $"{name} (PID {p.Id}) - {path}" : $"{name} (PID {p.Id})";
                        }
                        catch
                        {
                            entry = $"{name} (PID {p.Id})";
                        }

                        results.Add(entry);
                    }
                    catch
                    {
                        // ignore process access errors
                    }
                }

                results = results.Distinct().OrderBy(r => r).ToList();
            }
            catch
            {
                // ignore
            }

            return results;
        }

        // Sustained-sampling mode: takes CPU/memory readings at the start and end of the window (several minutes,
        // not one snapshot) so genuinely idle processes can be told apart from ones pulsing between fast bursts.
        public static List<ProcessSample> SampleBackgroundProcesses(TimeSpan duration, TimeSpan interval) =>
            BackgroundProcessSampler.SampleBackgroundProcesses(duration, interval);
    }
}
