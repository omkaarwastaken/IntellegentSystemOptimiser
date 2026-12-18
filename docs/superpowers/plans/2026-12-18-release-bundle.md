# Release Bundle Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Publish a ready-to-run `UtilitySuite.zip` on every change to the app.

**Architecture:** One script makes the ZIP, a second proves it works, and a GitHub workflow runs both before releasing.

**Tech Stack:** Windows PowerShell 5.1 or later, .NET 10 SDK, GitHub Actions, `gh`.

**Spec:** `docs/superpowers/specs/2026-12-18-release-bundle-design.md`

## Global Constraints

- The ZIP holds exactly `UtilitySuite.exe`, its five native display DLLs and `READ ME FIRST.txt`. Nothing is unpacked
  into Temp.
- 64-bit Windows; no .NET installation needed.
- No third-party packages or actions.

## Review Focus

- Folder names with spaces: the app still opens (Task 1 test unpacks into one).
- No .NET on the PC: nothing is loaded from an installed copy (Task 1 test).
- Stray files such as `.pdb` in the ZIP: the test fails (Task 1 test).
- A failed check: no release (Task 2, step order).
- Two quick pushes: releases don't overlap (Task 2, `concurrency`).

### Task 1: Make and prove the ZIP

**Files:** Create `Packaging/Test-Package.ps1`, `Packaging/New-Package.ps1`, `Packaging/READ ME FIRST.txt`

**Interfaces:** `New-Package.ps1 -Version <string> -Output <zip path>`; `Test-Package.ps1 -Package <zip path> [-Version <string>]`. Both fail with a non-zero exit code.

- [ ] Write `Test-Package.ps1`: exact contents, file version, window titled `Utility Suite` opens, no module from an installed .NET or `Temp\.net`
- [ ] Run it against a ZIP of today's ordinary build. Expected: FAIL on contents
- [ ] Write `New-Package.ps1` (single-file, self-contained, `win-x64` publish)
- [ ] Run both. Expected: PASS

### Task 2: Publish from GitHub

**Files:** Create `.github/workflows/release.yml`

- [ ] On push to `master` (not `**.md`, `docs/**`) or by hand: safety checks, `New-Package`, `Test-Package`, `gh release create`
- [ ] Push. Expected: run succeeds and the release's ZIP passes `Test-Package.ps1`

### Task 3: READMEs

**Files:** Modify `README.md`

- [ ] Lead with the download; move building to "For developers"; cover the unknown-publisher warning, updating and removing
- [ ] Check every link in the README
