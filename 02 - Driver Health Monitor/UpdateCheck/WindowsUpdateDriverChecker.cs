using System;
using System.Collections.Generic;
using System.Text.Json;
using UtilitySuite.DriverHealthMonitor.UpdateCheck.Models;
using UtilitySuite.Shared.Common;

namespace UtilitySuite.DriverHealthMonitor.UpdateCheck
{
    // Asks the Windows Update Agent itself - the same engine behind Windows' own "optional updates" - whether
    // it has found a driver update for this exact system. This is the only way to check "is there a newer
    // driver available" that doesn't involve scraping vendor websites (fragile, usually against their ToS,
    // and not something a well-behaved utility should do). It won't catch every update a vendor's own tool
    // (GeForce Experience, AMD Adrenalin, etc.) would find - only what the vendor has chosen to publish
    // through Windows Update - but it's accurate and legitimate for what it does cover.
    // Verified against a real pending update on a dev machine: a Lenovo "Universal Device Client" driver
    // installed at 26.8.0.29 was correctly reported available at 26.10.0.6, matched by HardwareID.
    public class WindowsUpdateDriverChecker : IWindowsUpdateDriverChecker
    {
        // A real search against Windows Update's driver catalog routinely takes well over a minute - longer
        // than every other ProcessRunner call in this codebase, all of which are near-instant local queries.
        private const int SearchTimeoutMs = 240000;

        private class RawUpdate
        {
            public string? Title { get; set; }
            public string? DriverManufacturer { get; set; }
            public string? DriverProvider { get; set; }
            public string? DriverModel { get; set; }
            public string? DriverClass { get; set; }
            public string? DriverHardwareID { get; set; }
            public string? DriverVerDate { get; set; }
        }

        private class RawResult
        {
            public int ResultCode { get; set; }
            public string? Error { get; set; }
            public List<RawUpdate>? Updates { get; set; }
        }

        public DriverUpdateSearchResult SearchAvailableDriverUpdates()
        {
            const string script =
                "$ErrorActionPreference = 'Stop'; " +
                "try { " +
                "  $session = New-Object -ComObject Microsoft.Update.Session; " +
                "  $searcher = $session.CreateUpdateSearcher(); " +
                "  $result = $searcher.Search(\"IsInstalled=0 and Type='Driver'\"); " +
                "  $updates = @(); " +
                "  foreach ($u in $result.Updates) { " +
                "    $updates += [PSCustomObject]@{ " +
                "      Title = $u.Title; " +
                "      DriverManufacturer = $u.DriverManufacturer; " +
                "      DriverProvider = $u.DriverProvider; " +
                "      DriverModel = $u.DriverModel; " +
                "      DriverClass = $u.DriverClass; " +
                "      DriverHardwareID = $u.DriverHardwareID; " +
                "      DriverVerDate = if ($u.DriverVerDate) { $u.DriverVerDate.ToString('o') } else { '' } " +
                "    } " +
                "  } " +
                "  [PSCustomObject]@{ ResultCode = [int]$result.ResultCode; Error = $null; Updates = $updates } | ConvertTo-Json -Depth 4 -Compress " +
                "} catch { " +
                "  [PSCustomObject]@{ ResultCode = -1; Error = $_.Exception.Message; Updates = @() } | ConvertTo-Json -Compress " +
                "}";

            try
            {
                var (exitCode, stdOut, stdErr) = ProcessRunner.Run(
                    "powershell.exe",
                    new[] { "-NoProfile", "-Command", script },
                    timeoutMs: SearchTimeoutMs);

                if (exitCode != 0 || string.IsNullOrWhiteSpace(stdOut))
                {
                    return new DriverUpdateSearchResult
                    {
                        Success = false,
                        Message = "Could not reach the Windows Update Agent (the Windows Update service may be disabled, " +
                                   "or there's no network connectivity). " +
                                   (string.IsNullOrWhiteSpace(stdErr) ? "" : $"Details: {stdErr.Trim()}")
                    };
                }

                var raw = JsonSerializer.Deserialize<RawResult>(stdOut);
                if (raw == null)
                {
                    return new DriverUpdateSearchResult { Success = false, Message = "Windows Update Agent returned an unreadable response." };
                }

                if (raw.Error != null)
                {
                    return new DriverUpdateSearchResult { Success = false, Message = $"Windows Update Agent error: {raw.Error}" };
                }

                // ResultCode: 2 = orcSucceeded, 3 = orcSucceededWithErrors (partial results, still usable).
                // 4 = orcFailed, 5 = orcAborted - treat those as a failure rather than silently reporting 0 updates.
                if (raw.ResultCode != 2 && raw.ResultCode != 3)
                {
                    return new DriverUpdateSearchResult
                    {
                        Success = false,
                        Message = $"Windows Update search did not complete successfully (ResultCode {raw.ResultCode})."
                    };
                }

                var result = new DriverUpdateSearchResult { Success = true };
                foreach (var u in raw.Updates ?? new List<RawUpdate>())
                {
                    result.Updates.Add(new DriverUpdateCandidate
                    {
                        Title = u.Title ?? string.Empty,
                        DriverManufacturer = u.DriverManufacturer ?? string.Empty,
                        DriverProvider = u.DriverProvider ?? string.Empty,
                        DriverModel = u.DriverModel ?? string.Empty,
                        DriverClass = u.DriverClass ?? string.Empty,
                        HardwareId = u.DriverHardwareID ?? string.Empty,
                        DriverVerDate = u.DriverVerDate ?? string.Empty
                    });
                }

                return result;
            }
            catch (Exception ex)
            {
                return new DriverUpdateSearchResult { Success = false, Message = $"Driver update check failed: {ex.Message}" };
            }
        }
    }
}
