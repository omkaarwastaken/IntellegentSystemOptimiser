using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UtilitySuite.BackgroundProcessIntelligence.Explanation.Models;

namespace UtilitySuite.BackgroundProcessIntelligence.Explanation
{
    // Reads the PE version resource (offline, no network) for the common case, and falls back to a small
    // curated table of well-known Windows process names for the cases (often core OS helper processes) where
    // version info is missing or unhelpful. Deliberately does not scrape "what is X.exe" websites live - see
    // research doc for why (unreliable, ad-driven, poor source of truth for a safety-focused tool).
    public class FileVersionDescriptionResolver : IProcessDescriptionResolver
    {
        private static readonly Dictionary<string, string> KnownProcesses = new(System.StringComparer.OrdinalIgnoreCase)
        {
            ["svchost.exe"] = "Windows service host - runs one or more Windows services in a shared process.",
            ["dwm.exe"] = "Desktop Window Manager - renders the Windows UI (window borders, transparency, taskbar effects).",
            ["explorer.exe"] = "Windows Explorer - the desktop shell (taskbar, Start menu, File Explorer windows).",
            ["MsMpEng.exe"] = "Windows Defender Antivirus - real-time protection engine.",
            ["RuntimeBroker.exe"] = "Runtime Broker - mediates permission checks for Microsoft Store/UWP apps.",
            ["SearchIndexer.exe"] = "Windows Search - background file/content indexer for fast Start menu search."
        };

        public ProcessDescription? Describe(string? executablePath, string processName)
        {
            if (!string.IsNullOrWhiteSpace(executablePath) && File.Exists(executablePath))
            {
                try
                {
                    var info = FileVersionInfo.GetVersionInfo(executablePath);
                    if (!string.IsNullOrWhiteSpace(info.FileDescription) || !string.IsNullOrWhiteSpace(info.CompanyName))
                    {
                        return new ProcessDescription
                        {
                            FileDescription = info.FileDescription,
                            ProductName = info.ProductName,
                            CompanyName = info.CompanyName,
                            Source = "PE version resource"
                        };
                    }
                }
                catch
                {
                    // Fall through to the known-process table.
                }
            }

            if (KnownProcesses.TryGetValue(processName, out var description))
            {
                return new ProcessDescription { FileDescription = description, Source = "Built-in reference table" };
            }

            return null;
        }
    }
}
