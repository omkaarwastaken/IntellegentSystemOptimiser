# Utility Suite

A simple Windows app for keeping a PC healthy, written for people who don't know (or want to know) how Windows
works inside.

## Opening it

Build `UtilitySuite.sln`, then run `UtilitySuite\bin\Debug\net10.0-windows\UtilitySuite.exe`, or set
`UtilitySuite` as the startup project in Visual Studio and press F5. It needs the .NET 10 SDK to build.

Press **Check my PC**. It only looks, and takes about half a minute. Then click anything marked "Take a look".

| On the home screen | What it does |
| --- | --- |
| Free up space | Deletes temporary files nothing has touched for a week. Old or large downloads are listed too, but only go if you tick them, and they go to the Recycle Bin. |
| Start up faster | On/off switches for apps that open with Windows. Nothing is uninstalled. |
| Unused apps | Closes apps that are running but idle. |
| Apps you may not need | Removes extras that came with Windows. |
| PC health | Free space, hard drive, recent crashes and device updates, in plain words. Read-only. |
| Repair Windows | Runs Windows' own repair tools. |

## What keeps the PC safe

- **Every rule is checked twice:** when the list is made, and again immediately before anything is changed.
- **"Don't know" means "leave it alone".** A program that can't be identified is never offered.
- **Never offered at all:** Windows itself, services, antivirus and VPN software, drivers, fan control, accessibility
  tools, virtual machines, and anything from Microsoft running in the background. See
  `Shared\ProcessSafety\ProtectedSoftware.cs`.
- **Files** are only ever removed from your Temp folder, Downloads, and folders you add to `ScanRoots.txt`. Links to
  other folders are never followed, and files in use are left alone. Only Temp files are deleted outright.
- **Start-up apps** use the same on/off setting as Task Manager, so they can be switched back on in either place.
- **Apps are asked to close** first. Forcing one to stop is always a separate question.
- **No administrator rights** by default. The few jobs that need them ask through the normal Windows prompt.

The protection goes by lists of names as well as by what Windows reports, so no list is ever complete. If something
appears that shouldn't, add its maker to `ProtectedSoftware.cs` and a line to the safety checks.

### Safety checks

Run these after changing any rule. They work on files and programs they create themselves, and clean up afterwards.

```
dotnet run --project Tests\UtilitySuite.SafetyChecks
```

## Project layout

```
UtilitySuite\                          The app: pages, and Services\ that turn results into plain words
Shared\                                Safety rules and helpers used by everything else
Intellegent System Optimiser\          Clean-up, start-up, extra apps, Windows repair
02 - Driver Health Monitor\            Drivers, temperature, hard drive
03 - Background Process Intelligence\  Who made a program, and can it be trusted
04 - Crash Analyzer\                   Crash history and crash dumps
Tests\UtilitySuite.SafetyChecks\       Proves that protected things stay protected
```

The four component projects can still be run on their own as console tools. They show technical detail the app leaves
out (services, scheduled tasks, Windows features, temperatures, crash dumps) and use the same safety rules.

None of the projects need NuGet packages.

## Not done yet

- Temperatures beyond the basic Windows sensor, and detailed hard drive (SMART) values
- An opt-in for the VirusTotal lookup in Background Process Intelligence
- Testing the crash dump reader against more real crash dumps

The design comes from `windows-utility-research.md`, which lists its sources.
