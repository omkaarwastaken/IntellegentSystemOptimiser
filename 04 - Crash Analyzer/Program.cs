using System;
using System.IO;
using System.Linq;
using UtilitySuite.CrashAnalyzer.EventLogs;
using UtilitySuite.CrashAnalyzer.Ingestion;
using UtilitySuite.CrashAnalyzer.Reliability;
using UtilitySuite.CrashAnalyzer.Reporting;

namespace UtilitySuite.CrashAnalyzer
{
    public class Program
    {

        public static void Main(string[] args)
        {
            // Launched directly with no arguments - show a menu instead of silently defaulting to the
            // dump list below. Explicit arguments still run that single view directly, for
            // scripting/automation and for the UtilitySuite menu. Everything here is read-only - this
            // component is forensics only and never repairs anything.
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
                Console.WriteLine("Crash Analyzer");
                Console.WriteLine("===============");
                Console.WriteLine("This component is read-only - forensics only, it never repairs anything.");
                Console.WriteLine();
                Console.WriteLine("1. List available minidumps");
                Console.WriteLine("2. Generate a plain-English report for a dump");
                Console.WriteLine("0. Exit");
                Console.WriteLine();
                Console.Write("Select an option: ");

                var selection = Console.ReadLine()?.Trim();
                switch (selection)
                {
                    case "0":
                        return;
                    case "1":
                        RunList();
                        break;
                    case "2":
                        RunList();
                        Console.WriteLine();
                        Console.Write("Full path of a dump to analyze (or press Enter to cancel): ");
                        var dumpPath = Console.ReadLine()?.Trim();
                        if (string.IsNullOrEmpty(dumpPath))
                        {
                            Console.WriteLine("Canceled.");
                        }
                        else
                        {
                            RunReport(dumpPath);
                        }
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
            if (args.Length >= 2 && string.Equals(args[0], "report", StringComparison.OrdinalIgnoreCase))
            {
                RunReport(args[1]);
                return;
            }

            RunList();
        }

        // Default mode: list available minidumps. Purely read-only, like every mode in this component - see
        // research doc: Crash Analyzer is the lowest-risk component of the four (forensics only, never repairs).
        private static void RunList()
        {
            Console.WriteLine("Crash Analyzer - available minidumps (read-only)");
            Console.WriteLine();

            var anyFound = false;
            foreach (var (label, folder) in MinidumpLocator.KnownFolders)
            {
                if (!Directory.Exists(folder))
                {
                    Console.WriteLine($"No {label} dumps - folder not found at {folder}.");
                    continue;
                }

                var dumps = MinidumpLocator.FindDumps(folder);
                if (dumps.Count == 0)
                {
                    Console.WriteLine($"No {label} dumps found in {folder}.");
                    continue;
                }

                anyFound = true;
                Console.WriteLine($"{label} ({folder}):");
                foreach (var dump in dumps)
                {
                    Console.WriteLine($"  {File.GetLastWriteTimeUtc(dump):u}  {dump}");
                }
            }

            if (!anyFound)
            {
                Console.WriteLine();
                Console.WriteLine("No minidumps found in either location.");
                return;
            }

            Console.WriteLine();
            Console.WriteLine("Run with 'report <dumpPath>' for a full plain-English report.");
        }

        private static void RunReport(string dumpPath)
        {
            var generator = new CrashReportGenerator(
                new CdbMinidumpAnalyzer(),
                new WindowsEventLogCorrelator(),
                new WmiReliabilityHistoryReader());

            var report = generator.Generate(dumpPath);

            Console.WriteLine("Crash Analyzer - report");
            Console.WriteLine("========================");
            Console.WriteLine(report.PlainEnglishSummary);
        }
    }
}
