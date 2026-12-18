using UtilitySuite.Shared.ProcessSafety.Models;

namespace UtilitySuite.Shared.ProcessSafety
{
    public interface IProcessSafetyValidator
    {
        ProcessSafetyDecision Validate(ProcessSample sample);
    }
}
