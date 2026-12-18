namespace UtilitySuite.BackgroundProcessIntelligence.Enumeration.Models
{
    public class ProcessInfo
    {
        public int Pid { get; set; }
        public int ParentPid { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ExecutablePath { get; set; }
        public string? CommandLine { get; set; }
    }
}
