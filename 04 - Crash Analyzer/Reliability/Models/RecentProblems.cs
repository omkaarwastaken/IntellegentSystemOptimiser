using System.Collections.Generic;

namespace UtilitySuite.CrashAnalyzer.Reliability.Models
{
    public class RecentProblems
    {
        // One entry per blue screen, newest first. Null when Windows didn't record a readable code.
        public List<uint?> BlueScreenCodes { get; set; } = new();

        // Power loss or a freeze that needed the power button held down - not counting blue screens.
        public int SuddenShutdowns { get; set; }

        public List<(string AppName, int Count)> AppCrashes { get; set; } = new();
    }
}