# 02 - Driver Health Monitor

Read-only by default. Detects outdated/unsigned drivers, reads ACPI thermal zones, checks SMART failure
prediction, and (only when the user applies a change through Device Manager/Windows Update themselves) can
export the current driver + create a restore point first. It never installs, downloads, or auto-updates a
driver - see the research doc's Cross-Component Safety Framework.

Running with no arguments shows an interactive menu (inventory / temperature / disk health / crash correlation),
all read-only. Running with one of the subcommands below runs that single view directly.

## Subcommands
- (none) - list installed drivers (`Win32_PnPSignedDriver`), flagging unsigned ones
- `temperature` - list ACPI thermal zones (WMI baseline)
- `diskhealth` - SMART failure-prediction status per disk
- Menu option 4 (crash correlation) - lists minidumps from both `C:\Windows\Minidump` (kernel/BSOD) and
  `%LOCALAPPDATA%\CrashDumps` (WER LocalDumps, application crashes), analyzes a chosen dump via Crash Analyzer's
  `cdb.exe` pipeline, and cross-references its faulting module against this machine's installed-driver
  inventory by binary file name - so a driver-attributed crash shows manufacturer/version/signed status instead
  of a bare file name. Requires the `04 - Crash Analyzer` project (`DriverCrashCorrelator.cs`).

## What's a sketch vs. production-ready
- **Solid / real:** driver inventory, thermal-zone reads, SMART predict-failure reads, driver export + restore
  point before a change, the driver-fault bug-check lookup table, crash/driver correlation (menu option 4).
- **TODO, flagged in code:** a LibreHardwareMonitor-backed temperature reader (richer than ACPI zones); a
  `smartctl`-backed disk reader for actual SMART attribute values (Reallocated/Pending/Uncorrectable counts)
  instead of just the pass/fail boolean. Temperature/SMART are both already behind `IThermalReader`/
  `IDiskFailurePredictor` interfaces, so a fake implementation can be swapped in for testing (VirtualBox exposes
  no real sensors) without touching production code.

## Sources
See the main research doc (`windows-utility-research.md`) section 2 for the full source list this was built from.
