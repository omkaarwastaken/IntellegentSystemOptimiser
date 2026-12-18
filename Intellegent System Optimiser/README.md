# Intellegent System Optimiser

The clean-up, start-up, extra-app and Windows repair engine behind Utility Suite. Most people should use the
`UtilitySuite` app instead; this console tool is for seeing the technical detail.

Run it with no arguments for a menu, or with one of these. Each lists what it found and needs a typed confirmation
before changing anything.

- `cleanup` (type `DELETE`) - temporary files untouched for 7 days, empty folders, downloads that are over 90 days old
  or over 100 MB, and exact copies of files in the same folder. Only looks in your Temp folder, Downloads, and the
  folders in `ScanRoots.txt` (created next to the program on first run). `C:\Windows\Temp` is left to Windows. Only
  Temp files are deleted outright; everything else goes to the Recycle Bin. Files in use are left alone.
- `debloat` (type `REMOVE`) - removes Store apps that are on a fixed list of known extras. Anything else, and anything
  Windows marks as part of itself, is refused.
- `startup` (type `DISABLE`) - switches start-up apps off using the same setting as Task Manager, so they can be
  switched back on there. Windows, security, driver and unidentified entries are refused.
- `process` (type `CLOSE`) - watches for 2 minutes, then offers to close idle background apps.
- `repair` (type `REPAIR`) - runs DISM and SFC, and reports what they found. Needs administrator rights.

Items that deserve a second thought are asked about one at a time.

The search code is in `Enumerators`. The code that makes changes is in `Cleanup`, `Debloat`, `Startup` and `Repair`,
each with its own safety validator. Rules about programs are shared, in `Shared\ProcessSafety`.
