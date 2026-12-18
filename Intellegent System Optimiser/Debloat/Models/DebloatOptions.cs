namespace IntellegentSystemOptimiser.Debloat.Models
{
    public class DebloatOptions
    {
        // Also remove the copy Windows keeps for setting up new user accounts. Off by default: that changes the
        // PC for everyone who uses it, not just the person who asked.
        public bool RemoveProvisioned { get; set; } = false;
    }
}
