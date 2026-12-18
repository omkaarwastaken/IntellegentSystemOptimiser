using IntellegentSystemOptimiser.Startup.Models;

namespace IntellegentSystemOptimiser.Startup.Validation
{
    public interface IStartupSafetyValidator
    {
        StartupSafetyDecision Validate(StartupCandidate candidate);
    }
}
