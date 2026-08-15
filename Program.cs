using System;
using IntellegentSystemOptimiser.Enumerators;

namespace IntellegentSystemOptimiser
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("Intelligent System Optimiser - Read-only discovery mode");
            Console.WriteLine();

            try
            {
                var features = FeatureEnumerator.ListOptionalFeatures();
                var junk = JunkFileEnumerator.FindJunkFiles();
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
    }
}
