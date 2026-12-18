# 04 - Crash Analyzer

Purely read-only forensics - the lowest-risk component of the four. Lists and analyzes minidumps, correlates
Event Viewer entries and Reliability Monitor history around the crash time, and produces a plain-English report
(bug check -> cause -> faulting driver -> recommended next step), the way WhoCrashed/BlueScreenView do.

Running with no arguments shows an interactive menu (list dumps / generate a report), both read-only.

## Subcommands
- (none) - list minidumps found in both `C:\Windows\Minidump` (kernel/BSOD dumps) and `%LOCALAPPDATA%\CrashDumps`
  (WER LocalDumps - where ordinary application crashes land; these never show up in `C:\Windows\Minidump`)
- `report <dumpPath>` - full analysis + correlated events + reliability context + plain-English summary. Handles
  both kernel dumps (bug check code) and application-crash dumps (faulting module/bucket ID, no bug check) -
  both get correlated events and reliability history, not just the kernel case.

## Requirements
- `cdb.exe` (Windows SDK "Debugging Tools for Windows" component) must be installed for full analysis; without
  it, `report` explains what's missing instead of failing silently.
- First-use symbol resolution needs internet access to Microsoft's public symbol server; subsequent runs reuse
  the local cache (`_NT_SYMBOL_PATH`, defaults to `C:\SymbolCache`).

## What's a sketch vs. production-ready
- **Solid / real:** minidump listing, cdb.exe invocation + regex extraction of bug check/module/bucket ID,
  Event Viewer correlation via `Get-WinEvent`, Reliability Monitor reads, the bug-check-to-plain-English catalog.
- **TODO, flagged in code:** the cdb output-parsing regexes are a starting point - worth widening against a
  handful of real dumps, since `!analyze -v` formatting varies a bit by bug check type; a fallback DbgHelp-based
  in-process analyzer for machines without the Windows SDK installed.

## Sources
See the main research doc (`windows-utility-research.md`) section 4 for the full source list this was built from.
