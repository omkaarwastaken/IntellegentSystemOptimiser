# Utility Suite

A simple Windows app that helps you keep your PC healthy. It finds leftover files, apps that slow down start-up and
signs of trouble, explains them in plain words, and lets you decide what to do. You don't need to know how Windows works.

![The home screen after checking a PC](docs/home.png)

### [Download Utility Suite](https://github.com/omkaarwastaken/IntellegentSystemOptimiser/releases/latest/download/UtilitySuite.zip)

**New here?** [Install it](#install-it), then follow [Your first five minutes](#your-first-five-minutes).

- [What you need](#what-you-need)
- [Install it](#install-it)
- [Your first five minutes](#your-first-five-minutes)
- [What each button does](#what-each-button-does)
- [Look after more than one PC](#look-after-more-than-one-pc) (optional)
- [What it will never touch](#what-it-will-never-touch)
- [How to undo things](#how-to-undo-things)
- [If something goes wrong](#if-something-goes-wrong)
- [Common questions](#common-questions)
- [Updating and removing it](#updating-and-removing-it)
- [For advanced users](#for-advanced-users)
- [For developers](#for-developers)

## What you need

A PC with 64-bit **Windows 10 or 11**. It has been tested on Windows 11 only. There is nothing else to install.

You don't need to be an administrator to open the app. Windows asks for permission for the few jobs that need it.

## Install it

1. **[Download UtilitySuite.zip](https://github.com/omkaarwastaken/IntellegentSystemOptimiser/releases/latest/download/UtilitySuite.zip)**
   (about 60 MB). This link always gives you the newest version.
2. **Unpack it.** Right-click the ZIP file, choose **Extract All**, and pick a folder you'll keep, such as Documents.
3. **Open it.** In the unpacked folder, double-click `UtilitySuite.exe`.

**If Windows says "Windows protected your PC",** click **More info**, then **Run anyway**. Windows shows this for apps it
doesn't know yet, and this one isn't signed with a paid certificate. Only do this if you downloaded it from this page.

**To open it next time,** right-click `UtilitySuite.exe` and choose **Show more options > Send to > Desktop (create
shortcut)**. Don't move the file itself, because it needs the files around it.

**To use it on another PC,** do the same there, or copy the whole unpacked folder. You can also
[look after that PC from this one](#look-after-more-than-one-pc).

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

**How often?** Once a month is plenty. The app doesn't run by itself, unless you choose to let another PC look after this one.

**The golden rule:** if you don't recognise something, leave it alone.

## What each button does

### Free up space

Removes files you no longer need.

- **Leftover files** are temporary files that apps left behind. They're listed once nothing has touched them for a week,
  or for just a day if they're from before you last signed in to Windows. They are ticked for you. Cleaning them up
  **deletes them for good**. Click **See the files** to look first.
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

### My PCs

For looking after your other PCs from this one. If you only have one PC, you can ignore it. The next section explains it.

## Look after more than one PC

If you have several PCs at home or at work, you can check and tidy all of them from one. Call that one your **main PC**.
Every list, button and question appears there, so you don't have to walk to the others.

**This is optional.** It's off until you set it up, and everything else in the app works without it.

![The My PCs page, with this PC and one other](docs/my-pcs.png)

### What you need

- The newest Utility Suite on each PC. [Download it](#install-it) on each one.
- All the PCs on the same network. Wi-Fi, a cable or both is fine, if they go to the same router. A guest Wi-Fi often keeps
  PCs apart, so use the normal one.
- The other PC switched on, with someone signed in. It can't be reached while it's asleep.

### Set it up

You do this once for each PC you want to look after.

**On the other PC:**

1. Open Utility Suite and click **My PCs**.
2. Switch on **Let another PC look after this one**. Read the message, click **Switch on**, then choose **Yes** when Windows
   asks for permission.
3. A small window shows a code, such as `K7MP-4XQ9`. Leave it open. The code works once, for up to 10 minutes.

**On your main PC:**

4. Open Utility Suite, click **My PCs**, then **Add a PC**.
5. Choose the other PC, type the code, and give the PC a name you'll recognise, such as "Dad's laptop". Click **Add**.

If the other PC says **found, but not set up yet**, it's on your network but steps 1 to 3 haven't been done on it. Do them
there, then click **Look again**.

From then on the two PCs find each other by themselves whenever both are on.

### Use it

On your main PC, open **My PCs**:

| To do this | Click |
| --- | --- |
| See how all the ticked PCs are doing | **Check ticked PCs**. It only looks. |
| Remove leftover files from all of them | **Free up space on ticked PCs**. It shows how much it found on each PC, and asks you once before deleting. |
| Do anything else on one PC | The PC's name. You get the usual pages, with that PC's name at the top. |

- You can start something on one PC, go back, and carry on with another. The list shows what each one is doing.
- Downloads and apps are always chosen one PC at a time, because what can go is different on each.
- Every question about another PC starts with its name, so check that before you answer.
- A repair runs without anyone at that PC. Restart it afterwards, when it suits whoever uses it.
- To install Windows updates, you still need to go to that PC.

### What the other PC shows, and how to stop

While your main PC is connected, a small window on the other PC says so. Closing that window only hides it. If you stop
while something is being changed, that one thing is finished first, and nothing new is started.

| To do this | Where | How |
| --- | --- | --- |
| Stop for now | The other PC | Click **Disconnect** in the small window. It stays disconnected until you click **Allow again** or restart that PC. |
| Stop for good | The other PC | In **My PCs**, switch off **Let another PC look after this one**. It stops at once. Then choose **Yes** so that Windows can remove the helper. |
| Take a PC off your list | Your main PC | In **My PCs**, click **Remove** beside it. Nothing on that PC changes. |

### Is it safe?

- **Only add PCs you own, or whose owner agrees.** Give a code only to someone you trust.
- Your main PC can do the jobs in this app on the other PC, and nothing else. The other PC checks every item against its own
  [protection rules](#what-it-will-never-touch) first.
- Your main PC sees the **names** of files and apps those jobs are about. It can't see that PC's screen, or what's in its
  files.
- The connection is encrypted and goes directly from one PC to the other, not over the internet. A PC can only be looked
  after by a PC that was added with its code.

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
| Deleted leftover files | This can't be undone. They were temporary files unused for at least a day. |
| Switched off a start-up app | Switch it back on in **Start up faster**, or in Task Manager under **Startup apps**. |
| Closed an app | Open it again from the Start menu, or restart your PC. |
| Removed an app | Search for it in the **Microsoft Store**. Anything saved inside it is gone, and retired apps may not be there. |
| Repaired Windows | Search the Start menu for **Create a restore point**, open it, and click **System Restore**. |

## If something goes wrong

| What you see | What to do |
| --- | --- |
| "Windows protected your PC" | See [Install it](#install-it). Only continue if you downloaded the app from this page. |
| Your browser says the file isn't often downloaded | Choose to keep it, if you downloaded it from this page. |
| The app won't open | Unpack the whole ZIP first, using **Extract All**. Don't open the app from inside the ZIP. |
| The app won't open after you moved it | Put `UtilitySuite.exe` back with its other files, and use a shortcut instead. |
| Your Temp folder still has files in it after a clean-up | That's normal. Newer files may belong to an app that's open. Restart your PC, then look again the next day. Empty folders go after a week. |
| "Windows wasn't given permission" | Try again and choose **Yes**. If it wants a password, ask whoever set up the PC. |
| "Windows couldn't fix everything" after a repair | Restart, check your internet connection, and try once more. If it keeps happening, ask someone for help. |
| "Found, but not set up yet" beside your other PC | On that PC, open the newest Utility Suite, click **My PCs**, and switch on **Let another PC look after this one**. Then click **Look again** on your main PC. If it's already on there, sign in to that PC, or restart it. |
| Your other PC isn't listed at all when you add it | Check that it's on, on the same network, and that **Let another PC look after this one** is on there. Click **Look again**, or type the name shown under its code. |
| "That code isn't right" or "isn't showing a code" | On the other PC, open **My PCs**, click **Show a code**, and type the new code. |
| "Not connected" beside a PC | Wake that PC and sign in. It reconnects by itself within about 10 seconds. If not, restart it. |
| "That PC has a different version" | [Update both PCs](#updating-and-removing-it), including the helper on the other one. |
| "We lost the connection" | That PC may still be finishing. When it's connected again, open the page again to see. |
| "Something didn't work" | Try again. If it keeps happening, note the message and [report it](https://github.com/omkaarwastaken/IntellegentSystemOptimiser/issues). |

## Common questions

**Is it safe to press Check my PC?** Yes. It only looks.

**Does it replace my antivirus?** No. Keep your antivirus on.

**Does it send my information anywhere?** No. It has no accounts, adverts or tracking. It only goes online through
Windows' own tools, when you check for device updates or repair Windows. If you set up **My PCs**, your own PCs also talk
directly to each other, [inside your network](#is-it-safe). While **Add a PC** is open, it also asks the Windows PCs on your
network for their names, so it can show which ones aren't set up yet.

**Will it make my PC much faster?** It helps most if your drive is nearly full or many apps open at start-up. Otherwise
the difference may be small.

**Why are apps missing from the lists?** They're either protected or couldn't be identified.

**Do I need to keep it open?** No. Close it when you're done. A PC that's looked after by another one doesn't need it open
either, because its helper starts by itself when you sign in.

**Can I look after a PC in another house?** No. It only works between PCs on the same network.

## Updating and removing it

**To update,** close the app, then [download it](#install-it) again and unpack it into a new folder. Then delete the old
folder and make a new shortcut. The app doesn't update itself. The
[releases page](https://github.com/omkaarwastaken/IntellegentSystemOptimiser/releases) lists every version. If you made
your own `ScanRoots.txt` list, copy it across first.

If another PC looks after this one, its helper stays on the old version until you update it too: open the new version, click
**My PCs**, then **Update**, and choose **Yes** when Windows asks. Your main PC stays connected to it as before.

**To remove it,** first open **My PCs** and switch off **Let another PC look after this one**, if it's on. Then delete its
folder and shortcut. It also keeps small records of the changes it made, which you can
delete too: press Windows+R, paste `%LOCALAPPDATA%\IntelligentSystemOptimiser`, and press Enter. Apps you switched off
stay off, so switch them back on first if you want them.

---

## For advanced users

Most people can stop reading here.

### Clean up more folders

Open the app's **Free up space** page once. This creates `ScanRoots.txt` next to `UtilitySuite.exe`. Add one full folder
path per line. They're treated like Downloads: nothing is ticked for you, and everything goes to the Recycle Bin. Windows
and program folders are always refused. The results appear under "From your Downloads". When a PC is looked after from
another one, these extra folders are left out.

### What "Let another PC look after this one" adds

With your permission, it adds these to that PC. Switching it off removes them again.

- A copy of the app in `C:\Program Files\Utility Suite`, where other programs can't change it. It starts when you sign in.
- Windows Firewall rules called "Utility Suite helper". They let only that copy answer, only on port 47821 (TCP and UDP),
  and only to PCs on the same network.
- A scheduled task called "Utility Suite helper jobs". It can do two things without asking again: repair Windows, and switch
  start-up apps that all users share on or off.

If the PC can't be found by name, type its address instead. On that PC, it's under **Settings > Network & internet**, in the
properties of its connection, as **IPv4 address**.

### Command-line tools

Four console tools show technical detail that the app leaves out. They follow the same protection rules. They aren't in the
download, so [get the code](#build-it-yourself) first, then run them from its main folder. With no extra words, each one opens a menu.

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

### Build it yourself

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (Windows x64).
2. Get the code: click the green **Code** button at the top of this page, then **Download ZIP**, and unpack it. Or use
   `git clone`.
3. In the folder that contains `UtilitySuite.sln`, run:

   ```powershell
   dotnet build UtilitySuite.sln -c Release
   ```

   ```powershell
   .\UtilitySuite\bin\Release\net10.0-windows\UtilitySuite.exe
   ```

Warnings saying `net6.0` is out of support are expected.

| What you see | What to do |
| --- | --- |
| `dotnet` is not recognized | Install the SDK, then open a new command window. |
| "Project or solution file not found" | Open the folder that contains `UtilitySuite.sln`. |
| "The current .NET SDK does not support targeting .NET 10.0" | Your SDK is too old. Install .NET 10. |
| A file is being used by another process | Close Utility Suite, then build again. |

### Releases

Every push to `master` that changes more than `.md` files or `docs\` publishes a new version by itself. GitHub runs the
safety checks, makes `UtilitySuite.zip`, opens the app from it, and only then publishes. If a step fails, the previous
download stays up, and the **Actions** tab shows why. To publish by hand, open **Actions > Release > Run workflow**.

To make and check the same ZIP on your PC:

```powershell
powershell -ExecutionPolicy Bypass -File Packaging\New-Package.ps1 -Version 1.0.0 -Output UtilitySuite.zip
```

```powershell
powershell -ExecutionPolicy Bypass -File Packaging\Test-Package.ps1 -Package UtilitySuite.zip
```

### Safety checks

Run these after any change. They use files and programs they create themselves, and clean up afterwards. They finish with
a line such as `390 passed, 0 failed.` The total varies with what's running on your PC; the failures must be 0.

```powershell
dotnet run --project Tests\UtilitySuite.SafetyChecks
```

To run only one half, add `-- --my-pcs` (the connection between PCs) or `-- --not-my-pcs` (everything else). Switching the
helper on and off for real is only checked in a window opened as administrator, on a PC where it's off. GitHub does that for
every release.

To try **My PCs** with only one PC, start a pretend second one. It has made-up files and apps, and can only be reached from
the same PC:

```powershell
dotnet run --project Tests\UtilitySuite.SafetyChecks -- --pretend-pc
```

Then open the app, choose **My PCs > Add a PC**, and type the code from the pretend PC's window. Untick **This PC** before you
try a clean-up, because that one is real.

If the app ever offers something it shouldn't, add its maker to `Shared\ProcessSafety\ProtectedSoftware.cs`, and a line
to the safety checks.

### Project layout

```
UtilitySuite\                          The app: pages, Services\ that turn results into plain words, and
                                       Remote\ that connects PCs to each other
Shared\                                Safety rules and helpers used by everything else
Intellegent System Optimiser\          Clean-up, start-up, extra apps, Windows repair
02 - Driver Health Monitor\            Drivers, temperature, hard drive
03 - Background Process Intelligence\  Who made a program, and can it be trusted
04 - Crash Analyzer\                   Crash history and crash dumps
Packaging\                             Makes the download, and proves that it works
Tests\UtilitySuite.SafetyChecks\       Proves that protected things stay protected
```

The app targets .NET 10, and the rest .NET 6. No third-party packages are used. In Visual Studio, open `UtilitySuite.sln`,
set `UtilitySuite` as the startup project, and press F5.

How **My PCs** works, and why, is in [its design](docs/superpowers/specs/2026-12-20-my-pcs-design.md).

### Known gaps

- The elevated jobs (Repair Windows, and start-up apps shared by all users) and removing built-in apps haven't had a full
  test run yet.
- .NET 6 no longer gets security updates, so the component projects should move to .NET 10.
- Temperatures come only from the basic Windows sensor, and drive health is pass or fail.

Please update the README files in the same commit as any change they describe.
