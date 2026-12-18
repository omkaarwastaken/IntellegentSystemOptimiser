using IntellegentSystemOptimiser.Debloat.Models;
using IntellegentSystemOptimiser.Enumerators;

namespace IntellegentSystemOptimiser.Debloat.Validation
{
    public interface IDebloatSafetyValidator
    {
        DebloatSafetyDecision Validate(AppxPackageInfo package);
    }
}
