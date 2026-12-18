# Crash Analyzer (advanced)

Explains why Windows or an app crashed, using the crash files ("minidumps") that Windows saves. **It only looks: it never
repairs anything.** Most people only need **PC health** in [Utility Suite](../README.md).

## Running it

Build the suite first, as described in the [main README](../README.md#install-it). Then, from the main folder:

```powershell
dotnet run --project "04 - Crash Analyzer"
```

1. Choose **1** to list the crash files. Those in `C:\Windows\Minidump` are Windows blue screens, and those in
   `%LOCALAPPDATA%\CrashDumps` are app crashes.
2. Copy the full path of the one you want, usually the newest.
3. Choose **2**, paste the path, and press Enter. The report gives the likely cause and what to do next.

To skip the menu: `dotnet run --project "04 - Crash Analyzer" -- report "C:\Windows\Minidump\example.dmp"`

**No files listed?** Either nothing has crashed, or Windows isn't set to save crash files.

**Can't open a blue screen file?** Run it as administrator: right-click the Start button, choose **Terminal (Admin)**, go
to the main folder, and run the same command.

## One extra tool for full reports

Full reports need Microsoft's free **Debugging Tools for Windows**. Download the
[Windows SDK](https://developer.microsoft.com/windows/downloads/windows-sdk/), and tick only **Debugging Tools for
Windows** during setup. Without it, the report tells you what's missing.

The first report needs the internet and can be slow, because it downloads information from Microsoft into
`C:\SymbolCache`. You can delete that folder at any time.

## Still to do

- Testing against more kinds of crash file
- A way to read crash files without the extra tool
