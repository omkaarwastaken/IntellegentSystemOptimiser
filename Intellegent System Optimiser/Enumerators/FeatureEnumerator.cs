using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace IntellegentSystemOptimiser.Enumerators
{
    public static class FeatureEnumerator
    {
        // Returns list of strings describing optional features and their state (Enabled/Disabled)
        public static List<string> ListOptionalFeatures()
        {
            var results = new List<string>();

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = UtilitySuite.Shared.Common.SystemTools.Resolve("dism.exe"),
                    Arguments = "/online /get-features /format:table",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var p = Process.Start(psi);
                if (p == null)
                    return results;

                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(5000);

                // Parse lines like: Feature Name : State
                using var reader = new StringReader(output);
                string? line;
                var lineRe = new Regex(@"^(\S.*?)\s+\s(Enabled|Disabled|Enable Pending|Disable Pending)$", RegexOptions.IgnoreCase);
                while ((line = reader.ReadLine()) != null)
                {
                    var match = lineRe.Match(line.Trim());
                    if (match.Success)
                    {
                        string name = match.Groups[1].Value.Trim();
                        string state = match.Groups[2].Value.Trim();
                        results.Add($"{name} - {state}");
                    }
                }
            }
            catch
            {
                // If DISM not available or failed, return empty list (caller will show message)
            }

            return results;
        }
    }
}
