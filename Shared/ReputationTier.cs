namespace UtilitySuite.Shared
{
    // Shared vocabulary across components (Background Process Intelligence, and anywhere else a "how suspicious
    // is this" signal is useful) so a tier always means the same thing. Deliberately has no "Malicious" value -
    // this suite never asserts a verdict, only a tier that prompts the user to look closer. See the research
    // doc's Cross-Component Safety Framework: "no silent auto-action on a heuristic".
    public enum ReputationTier
    {
        Unknown,
        Trusted,
        Caution,
        HighSuspicion
    }
}
