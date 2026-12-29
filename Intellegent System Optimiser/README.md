# System Optimiser (advanced)

The clean-up, start-up, extra-app and repair engine behind [Utility Suite](../README.md). **Most people should use the
app instead.** This console tool does the same jobs with more technical detail.

## Running it

Build the suite first, as described in the [main README](../README.md#install-it). Then, from the main folder:

```powershell
dotnet run --project "Intellegent System Optimiser"
```

This opens a numbered menu. Type a number and press Enter, or `0` to leave. **1. Discovery only** changes nothing, so start
there. To skip the menu, add a command: `dotnet run --project "Intellegent System Optimiser" -- cleanup`

| Menu | Command | What it does | Type this to go ahead |
| --- | --- | --- | --- |
| 1 | (menu only) | Lists everything it finds. Changes nothing. | |
| 2 | `cleanup` | Removes old temporary files, old or large downloads, exact copies and empty folders | `DELETE` |
| 3 | `debloat` | Removes known extra apps that came with Windows | `REMOVE` |
| 4 | `startup` | Switches off start-up apps, and some services and scheduled tasks | `DISABLE` |
| 5 | `process` | Watches for 2 minutes, then closes idle background apps | `CLOSE` |
| 6 | `repair` | Runs DISM and SFC, and reports what they found | `REPAIR` |

Each one lists what it found first. **Type the word in capitals to go ahead; anything else cancels.** Most items that
deserve a second thought are then asked about one by one.

Some jobs need administrator rights: `repair`, services, and anything shared by all users. Right-click the Start button,
choose **Terminal (Admin)**, go to the main folder, and run the same command.

## Good to know

- **Clean-up** only looks in your Temp folder, Downloads, and folders listed in `ScanRoots.txt`, which is created next to
  the program. Temporary files must be untouched for 7 days, or for 1 day if everything in the same folder inside Temp is
  also from before you last signed in. Downloads must be over 90 days old or over 100 MB. Only Temp files are deleted
  outright; the rest goes to the Recycle Bin.
- **Services** are only offered from a short list of ones most PCs can do without, such as offline maps. They aren't asked
  about one by one, so read the list before typing `DISABLE`.
- Windows, security, driver and unidentified programs are refused as start-up apps and when closing apps.

## Undoing start-up changes

A record of each entry is saved in `%LOCALAPPDATA%\IntelligentSystemOptimiser\Backups` before it's changed.

- **Apps:** switch them back on in Utility Suite, or in Task Manager under **Startup apps**.
- **Services** are set to Manual. Open **Services** from the Start menu, double-click the service, and set
  **Startup type** to **Automatic**.
- **Scheduled tasks** are disabled. Open **Task Scheduler**, right-click the task, and choose **Enable**.

## For developers

The search code is in `Enumerators`. The code that makes changes is in `Cleanup`, `Debloat`, `Startup` and `Repair`, each
with its own safety rules. Rules about programs are shared, in `Shared\ProcessSafety`.
