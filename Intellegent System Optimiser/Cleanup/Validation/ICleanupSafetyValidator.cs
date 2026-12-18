using IntellegentSystemOptimiser.Cleanup.Models;

namespace IntellegentSystemOptimiser.Cleanup.Validation
{
    public interface ICleanupSafetyValidator
    {
        CleanupSafetyDecision Validate(string path);
    }
}