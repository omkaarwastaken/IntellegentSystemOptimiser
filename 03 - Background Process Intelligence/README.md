# 03 - Background Process Intelligence

Read-only by default. Enumerates processes, scores each with an offline reputation tier (Authenticode
signature + path heuristic), resolves a plain-English description, and can sample CPU/RAM history. Closing a
process is confirmation-gated and graceful-first (WM_CLOSE, then a *separate* confirmation before
TerminateProcess), reusing `Shared.ProcessSafety.GracefulProcessTerminator`. That refuses anything
`SystemProcessGuard` protects: Windows, security software, drivers, background programs from Microsoft, and anything
it can't identify.

## Subcommands
- (none) - list processes with reputation tier + description (read-only)
- `history <processName>` - sample CPU%/working set for 30s
- `close <pid>` - graceful-then-confirmed-forced close

## What's a sketch vs. production-ready
- **Solid / real:** process enumeration, Authenticode-based reputation scoring, description resolution,
  graceful/forced close flow.
- **TODO, flagged in code:** wiring `VirusTotalHashReputationProvider` into the default `list` output (it's
  built and cached/rate-limit-aware, but deliberately NOT called automatically, since it's the only network
  call in the suite - needs an explicit opt-in flag once you decide how you want to gate it); the
  `AuthenticodeSignatureVerifier` P/Invoke (lives in Shared) should get a real test pass on a few known-signed
  and known-unsigned binaries before you trust its output.

## Sources
See the main research doc (`windows-utility-research.md`) section 3 for the full source list this was built from.
