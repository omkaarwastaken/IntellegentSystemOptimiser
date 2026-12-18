# Utility Suite

A simple Windows app that helps you keep your PC healthy. It finds leftover files, apps that slow down start-up and
signs of trouble, explains them in plain words, and lets you decide what to do. You don't need to know how Windows works.

![The home screen after checking a PC](docs/home.png)

**New here?** [Install it](#install-it), then follow [Your first five minutes](#your-first-five-minutes).

- [What you need](#what-you-need)
- [Install it](#install-it)
- [Your first five minutes](#your-first-five-minutes)
- [What each button does](#what-each-button-does)
- [What it will never touch](#what-it-will-never-touch)
- [How to undo things](#how-to-undo-things)
- [If something goes wrong](#if-something-goes-wrong)
- [Common questions](#common-questions)
- [Updating and removing it](#updating-and-removing-it)
- [For advanced users](#for-advanced-users)
- [For developers](#for-developers)

## What you need

- A PC with 64-bit **Windows 10 or 11**. It has been tested on Windows 11 only.
- The free **.NET 10 SDK** from Microsoft, which turns the code here into an app.
- An internet connection the first time you build it.

You don't need to be an administrator to open the app. Windows asks for permission for the few jobs that need it.

## Install it

There is no ready-made installer. You download the code and build the app once, which takes a few minutes.

1. **Install the .NET 10 SDK.** Go to <https://dotnet.microsoft.com/download/dotnet/10.0>. Under **SDK**, choose the
   Windows **x64** installer, run it, and follow the steps.
2. **Download Utility Suite.** At the top of this GitHub page, click the green **Code** button, then **Download ZIP**.
3. **Unpack it.** Right-click the ZIP file, choose **Extract All**, and pick a folder you'll keep, such as Documents.
   Don't use Downloads or a temporary folder.
4. **Open a command window there.** Open the unpacked folder so you can see `UtilitySuite.sln`. Click the address bar at
   the top, type `powershell`, and press Enter.
5. **Build it.** Paste this line and press Enter:

   ```powershell
   dotnet build UtilitySuite.sln -c Release
   ```

   Wait for **Build succeeded**. Yellow warnings saying `net6.0` is out of support are expected.
6. **Open it.** Paste this line and press Enter:

   ```powershell
   .\UtilitySuite\bin\Release\net10.0-windows\UtilitySuite.exe
   ```

**To open it next time,** go to `UtilitySuite\bin\Release\net10.0-windows`, right-click `UtilitySuite.exe`, and choose
**Show more options > Send to > Desktop (create shortcut)**. Don't move the file itself, because it needs the files
around it.

**To use it on another PC,** copy the whole `net10.0-windows` folder there, and install the **.NET Desktop Runtime 10**
(x64) from the same download page.

## Your first five minutes

1. Click **Check my PC**. It takes about half a minute, and only looks. Nothing is changed.
2. Read the label beside each row:

   | Label | What it means |
   | --- | --- |
   | Good | Nothing to do. |
   | Take a look | Worth clicking to see more. It isn't an emergency. |
   | Optional | Only if you feel like it. Nothing is wrong. |
   | Couldn't check | Windows didn't give an answer. Click the row to try again. |

3. Start with **Free up space**. Leave the ticks as they are and click **Clean up**.
4. Then look at **PC health** and follow any advice there.

Before anything is removed, closed or repaired, the app asks you first. Pressing Enter or Escape always picks the safe
answer. The only exception is the start-up switches, which act at once because you can simply switch them back.

**How often?** Once a month is plenty. The app never runs by itself.

**The golden rule:** if you don't recognise something, leave it alone.

## What each button does

### Free up space

Removes files you no longer need.

- **Leftover files** are temporary files that apps left behind and nothing has touched for at least a week. They are
  ticked for you. Cleaning them up **deletes them for good**. Click **See the files** to look first.
- **From your Downloads** lists files that are over 90 days old or over 100 MB, extra copies of the same file, and empty
  folders. Nothing here is ticked. Anything you tick goes to the **Recycle Bin**, and space is only freed when you empty
  the bin.

Files that are in use are left alone, so seeing "left alone" afterwards is normal.

### Start up faster

Shows apps that open by themselves when you turn on your PC, each with an on/off switch. Switch off the ones you don't
need straight away. They stay installed and still work when you open them.

Keep anything on that you rely on all the time, such as an app that backs up your files. Where it says "Windows will ask
for permission", the change affects everyone who uses the PC. The note at the bottom counts items that are hidden to
protect your PC.

### Unused apps

Watches your PC for 30 seconds, then lists apps that are running with no window open and doing almost nothing. Tick the
ones to close and click **Close apps**. Nothing is uninstalled, and you can open them again at any time.

If an app won't close, you're asked whether to **Stop anyway**. If you're not sure, choose **Leave running**, because
stopping it can interrupt a download or a backup.

### Apps you may not need

Lists extra apps that came with Windows, with a description of each. Tick any you never use and click **Remove apps**.
This removes them from your account, **along with anything saved inside them**. Read the yellow notes first: some
apps have been retired by Microsoft and may not be available again.

### PC health

Only looks, never changes anything.

| It checks | What to do if it says "look" |
| --- | --- |
| Storage space | Less than 10% is free. Use **Free up space**, or move large files to another drive. |
| Hard drive | **Copy your important files somewhere safe soon**, then ask a repair shop to check the drive. |
| Windows crashes | Follow the advice shown. Often the first step is **Check for updates**. |
| App crashes | An app has crashed 3 or more times in 30 days. Update or reinstall it. |
| Device updates | Click **Check for updates**, which can take a few minutes. Windows Update does the installing, if you choose to. |

### Repair Windows

Only use this if Windows is acting strangely, for example if parts of it won't open or keep crashing. It uses Windows'
own repair tools to find damaged Windows files and replace them. Your documents, photos and apps aren't touched.

1. Connect to the internet, and plug in a laptop.
2. Click **Repair Windows**, then **Start repair**, then **Yes** when Windows asks for permission.
3. Leave the new window open until it finishes. It can take half an hour, and you can keep using your PC.
4. Restart your PC afterwards.

It tries to save a restore point first, in case you want to go back. Windows only allows this if System Protection is on.

## What it will never touch

- Windows itself, and the services it runs on
- Antivirus, VPN and password apps
- Drivers and fan control, such as software from NVIDIA, Intel or your PC's maker
- Accessibility tools, such as screen readers, and virtual machines
- Your documents, photos, desktop and installed programs, when cleaning up files
- Anything it can't identify

Clean-up only looks in your temporary files, your Downloads, and folders you add yourself. Every item is checked again
just before anything happens to it.

No such list can be perfect, so the golden rule still applies: if you don't recognise it, leave it.

## How to undo things

| What you did | How to undo it |
| --- | --- |
| Removed something from Downloads | Open the **Recycle Bin**, right-click it, and choose **Restore**. |
| Deleted leftover files | This can't be undone. They were temporary files unused for at least a week. |
| Switched off a start-up app | Switch it back on in **Start up faster**, or in Task Manager under **Startup apps**. |
| Closed an app | Open it again from the Start menu, or restart your PC. |
| Removed an app | Search for it in the **Microsoft Store**. Anything saved inside it is gone, and retired apps may not be there. |
| Repaired Windows | Search the Start menu for **Create a restore point**, open it, and click **System Restore**. |

## If something goes wrong

| What you see | What to do |
| --- | --- |
| `dotnet` is not recognized | Install the .NET 10 **SDK**, then close the command window and open a new one. |
| "Project or solution file not found" while building | You're in the wrong folder. Open the one that contains `UtilitySuite.sln`. |
| "The current .NET SDK does not support targeting .NET 10.0" | Your SDK is too old. Install .NET 10. |
| The build says a file is being used by another process | Close Utility Suite, then build again. |
| Windows asks you to install .NET when you open the app | Install the **.NET Desktop Runtime 10** (x64). |
| The app won't open after you moved it | Put `UtilitySuite.exe` back with its other files, and use a shortcut instead. |
| "Windows wasn't given permission" | Try again and choose **Yes**. If it wants a password, ask whoever set up the PC. |
| "Windows couldn't fix everything" after a repair | Restart, check your internet connection, and try once more. If it keeps happening, ask someone for help. |
| "Something didn't work" | Try again. If it keeps happening, note the message and [report it](https://github.com/omkaarwastaken/IntellegentSystemOptimiser/issues). |

## Common questions

**Is it safe to press Check my PC?** Yes. It only looks.

**Does it replace my antivirus?** No. Keep your antivirus on.

**Does it send my information anywhere?** No. It has no accounts, adverts or tracking. It only goes online through
Windows' own tools, when you check for device updates or repair Windows.

**Will it make my PC much faster?** It helps most if your drive is nearly full or many apps open at start-up. Otherwise
the difference may be small.

**Why are apps missing from the lists?** They're either protected or couldn't be identified.

**Do I need to keep it open?** No. Close it when you're done.

## Updating and removing it

**To update,** download the ZIP again, unpack it into a new folder, and build it as before. Then delete the old folder and
make a new shortcut.

**To remove it,** delete its folder and shortcut. It also keeps small records of the changes it made, which you can
delete too: press Windows+R, paste `%LOCALAPPDATA%\IntelligentSystemOptimiser`, and press Enter. Apps you switched off
stay off, so switch them back on first if you want them.

---

## For advanced users

Most people can stop reading here.

### Clean up more folders

Open the app's **Free up space** page once. This creates `ScanRoots.txt` next to `UtilitySuite.exe`. Add one full folder
path per line. They're treated like Downloads: nothing is ticked for you, and everything goes to the Recycle Bin. Windows
and program folders are always refused. The results appear under "From your Downloads".

### Command-line tools

Four console tools show technical detail that the app leaves out. They follow the same protection rules. Run them from the
main folder, after building. With no extra words, each one opens a menu.

| Tool | What it's for | How to run it |
| --- | --- | --- |
| [System Optimiser](Intellegent%20System%20Optimiser/README.md) | Clean-up, start-up including services and tasks, Windows features | `dotnet run --project "Intellegent System Optimiser"` |
| [Driver Health Monitor](02%20-%20Driver%20Health%20Monitor/README.md) | Drivers, temperature, drive health (read-only) | `dotnet run --project "02 - Driver Health Monitor"` |
| [Background Process Intelligence](03%20-%20Background%20Process%20Intelligence/README.md) | What's running, and who made it | `dotnet run --project "03 - Background Process Intelligence"` |
| [Crash Analyzer](04%20-%20Crash%20Analyzer/README.md) | Crash dumps explained (read-only) | `dotnet run --project "04 - Crash Analyzer"` |

They were written for .NET 6. If one says it needs that version, run this first, in the same window:

```powershell
$env:DOTNET_ROLL_FORWARD = "LatestMajor"
```

## For developers

### Safety checks

Run these after any change. They use files and programs they create themselves, and clean up afterwards. They finish with
a line such as `281 passed, 0 failed.` The total varies with what's running on your PC; the failures must be 0.

```powershell
dotnet run --project Tests\UtilitySuite.SafetyChecks
```

If the app ever offers something it shouldn't, add its maker to `Shared\ProcessSafety\ProtectedSoftware.cs`, and a line
to the safety checks.

### Project layout

```
UtilitySuite\                          The app: pages, and Services\ that turn results into plain words
Shared\                                Safety rules and helpers used by everything else
Intellegent System Optimiser\          Clean-up, start-up, extra apps, Windows repair
02 - Driver Health Monitor\            Drivers, temperature, hard drive
03 - Background Process Intelligence\  Who made a program, and can it be trusted
04 - Crash Analyzer\                   Crash history and crash dumps
Tests\UtilitySuite.SafetyChecks\       Proves that protected things stay protected
```

The app targets .NET 10, and the rest .NET 6. No third-party packages are used. In Visual Studio, open `UtilitySuite.sln`,
set `UtilitySuite` as the startup project, and press F5.

### Known gaps

- The elevated jobs (Repair Windows, and start-up apps shared by all users) and removing built-in apps haven't had a full
  test run yet.
- .NET 6 no longer gets security updates, so the component projects should move to .NET 10.
- Temperatures come only from the basic Windows sensor, and drive health is pass or fail.

Please update the README files in the same commit as any change they describe.
