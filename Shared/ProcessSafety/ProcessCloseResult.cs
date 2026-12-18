namespace UtilitySuite.Shared.ProcessSafety
{
    public enum ProcessCloseOutcome
    {
        ClosedGracefully,
        ForceKilled,
        LeftRunning,
        Protected,
        Failed
    }

    public class ProcessCloseResult
    {
        public int Pid { get; set; }
        public string ProcessName { get; set; } = string.Empty;
        public ProcessCloseOutcome Outcome { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
