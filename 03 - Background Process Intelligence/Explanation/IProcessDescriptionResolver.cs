namespace UtilitySuite.BackgroundProcessIntelligence.Explanation
{
    public interface IProcessDescriptionResolver
    {
        Models.ProcessDescription? Describe(string? executablePath, string processName);
    }
}
