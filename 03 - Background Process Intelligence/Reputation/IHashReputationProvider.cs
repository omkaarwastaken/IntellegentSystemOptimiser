namespace UtilitySuite.BackgroundProcessIntelligence.Reputation
{
    public class HashReputationResult
    {
        public bool Found { get; set; }
        public int MaliciousEngineCount { get; set; }
        public int TotalEngineCount { get; set; }
        public string? Message { get; set; }
    }

    public interface IHashReputationProvider
    {
        HashReputationResult Lookup(string sha256Hash);
    }
}
