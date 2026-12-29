using System.Diagnostics;
using System.IO;
using IntellegentSystemOptimiser.Cleanup.Execution;
using IntellegentSystemOptimiser.Cleanup.Models;
using IntellegentSystemOptimiser.Cleanup.Validation;
using IntellegentSystemOptimiser.Common;
using IntellegentSystemOptimiser.Debloat.Models;
using IntellegentSystemOptimiser.Debloat.Validation;
using IntellegentSystemOptimiser.Enumerators;
using IntellegentSystemOptimiser.Startup.Execution;
using IntellegentSystemOptimiser.Startup.Models;
using IntellegentSystemOptimiser.Startup.Validation;
using Microsoft.Win32;
using UtilitySuite.Shared.Common;
using UtilitySuite.Shared.ProcessSafety;
using UtilitySuite.Shared.Safety;

// Proves that files, programs and settings the PC needs are never offered or removed. Run it after any change to
// a safety rule:   dotnet run --project Tests/UtilitySuite.SafetyChecks
//
// It works in its own folder inside Temp and on programs it starts itself, and puts everything back afterwards.
// A plain console program rather than a test framework, to keep the suite free of extra packages.

if (args is ["--wait"])
{
    Thread.Sleep(TimeSpan.FromSeconds(60)); // a harmless program for the checks below to close
    return 0;
}

// See PretendPc.cs.
if (args is ["--pretend-pc"])
{
    var pretendFolder = Path.Combine(CleanupFolders.Temp, "UtilitySuite.PretendPc");
    PretendPc.Show(pretendFolder);
    return 0;
}

// The checks for My PCs mostly wait for each other's answers, so they can run by themselves with --my-pcs, and be left
// out with --not-my-pcs.
var onlyMyPcs = args.Contains("--my-pcs");
var withMyPcs = !args.Contains("--not-my-pcs");

var counting = new Lock();
var failures = 0;
var passes = 0;

void Check(string what, bool ok)
{
    lock (counting)
    {
        if (ok)
        {
            passes++;
            return;
        }

        failures++;
        Console.WriteLine($"FAILED: {what}");

        // GitHub shows lines like this on the page of the run, where anyone can see them.
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
        {
            Console.WriteLine($"::error::{what.Replace("%", "%25").Replace("\r", "").Replace("\n", "%0A")}");
        }
    }
}

string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);

// The two halves can run at the same time, so each has its own folder.
var labName = onlyMyPcs ? "UtilitySuite.SafetyChecks.MyPcs" : "UtilitySuite.SafetyChecks";
var lab = Path.Combine(CleanupFolders.Temp, labName);
var outside = Path.Combine(CleanupFolders.Temp, labName + ".Outside");

// Temporary files are judged by the folder directly inside Temp that they're in, so these need folders of their own.
var quiet = Path.Combine(CleanupFolders.Temp, labName + ".Quiet");
var busy = Path.Combine(CleanupFolders.Temp, labName + ".Busy");
RemoveLab();
Directory.CreateDirectory(lab);
Directory.CreateDirectory(outside);

try
{
    if (withMyPcs) await new RemoteChecks(Check, lab).RunAsync();
    if (!onlyMyPcs) CheckThisPc();
}
finally
{
    RemoveLab();
}

Console.WriteLine($"{passes} passed, {failures} failed.");
return failures == 0 ? 0 : 1;

void CheckThisPc()
{
    CheckFilesThatMustNeverBeRemoved();
    CheckUnsafeFoldersAreRefused();
    CheckFileLinks();
    CheckAgeRules();
    CheckAbandonedFiles();
    CheckRemoval();
    CheckRunningPrograms();
    CheckClosingPrograms();
    CheckProgramNames();
    CheckStartUp();
    CheckBuiltInApps();
    CheckWindowsTools();
}

string MakeFile(string path, int ageDays)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, "test");
    File.SetCreationTime(path, DateTime.Now.AddDays(-ageDays));
    File.SetLastWriteTime(path, DateTime.Now.AddDays(-ageDays));
    return path;
}

void MakeLink(string link, string target)
{
    // A junction: unlike a symbolic link it needs no special rights, so it's the kind found in the wild.
    var (exitCode, _, error) = ProcessRunner.Run("cmd.exe", new[] { "/c", "mklink", "/J", link, target });
    if (exitCode != 0) throw new InvalidOperationException($"Couldn't create the test link: {error}");
}

void RemoveLab()
{
    foreach (var folder in new[] { lab, outside, quiet, busy })
    {
        if (!Directory.Exists(folder)) continue;

        // Links go first, on their own, so nothing they point to is touched. (.NET also reports an error when it
        // meets one while removing a whole folder without administrator rights.)
        foreach (var link in Directory.GetDirectories(folder).Where(path => File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)))
        {
            Directory.Delete(link, recursive: false);
        }

        Directory.Delete(folder, recursive: true);
    }
}

Process StartHelper() =>
    Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--wait") { CreateNoWindow = true, UseShellExecute = false })!;

void CheckFilesThatMustNeverBeRemoved()
{
    var validator = new CleanupSafetyValidator(CleanupFolders.All());
    var windows = Folder(Environment.SpecialFolder.Windows);

    foreach (var path in new[]
    {
        Path.Combine(windows, "explorer.exe"),
        Path.Combine(windows, "System32", "kernel32.dll"),
        Path.Combine(windows, "Temp"),
        Folder(Environment.SpecialFolder.ProgramFiles),
        Folder(Environment.SpecialFolder.CommonApplicationData),
        Folder(Environment.SpecialFolder.ApplicationData),
        Folder(Environment.SpecialFolder.LocalApplicationData),
        Folder(Environment.SpecialFolder.MyDocuments),
        Folder(Environment.SpecialFolder.DesktopDirectory),
        CleanupFolders.Temp,
        CleanupFolders.Downloads,
        Path.Combine(CleanupFolders.Temp, "..", "Microsoft"),
        @"\\?\" + Path.Combine(windows, "explorer.exe"),
        "explorer.exe",
        ""
    })
    {
        Check($"must refuse to remove '{path}'", validator.Validate(path) != CleanupSafetyDecision.Approved);
    }
}

void CheckUnsafeFoldersAreRefused()
{
    var target = MakeFile(Path.Combine(lab, "roots", "file.txt"), 30);
    var linkedRoot = Path.Combine(lab, "linked-root");
    MakeLink(linkedRoot, Path.GetDirectoryName(target)!);

    var explorer = Path.Combine(Folder(Environment.SpecialFolder.Windows), "explorer.exe");
    var drive = Path.GetPathRoot(explorer)!;

    foreach (var (root, path) in new[]
    {
        (drive, explorer),
        (drive, target),
        (Folder(Environment.SpecialFolder.Windows), explorer),
        (Path.Combine(drive, "PROGRA~1"), Directory.GetDirectories(Folder(Environment.SpecialFolder.ProgramFiles))[0]),
        (Folder(Environment.SpecialFolder.UserProfile), target),
        (Path.Combine(drive, "Users"), target),
        (linkedRoot, Path.Combine(linkedRoot, "file.txt"))
    })
    {
        Check($"must not accept '{root}' as a folder to clean",
            new CleanupSafetyValidator(new[] { root }).Validate(path) == CleanupSafetyDecision.BlockedOutsideScope);
    }
}

void CheckFileLinks()
{
    var precious = MakeFile(Path.Combine(outside, "precious.txt"), 400);
    var link = Path.Combine(lab, "link");
    MakeLink(link, outside);

    Check("must not look inside a linked folder",
        !SafeFileWalker.EnumerateFiles(lab, includeSubfolders: true).Any(file => file.Name == "precious.txt"));

    var validator = new CleanupSafetyValidator(CleanupFolders.All());
    Check("must refuse a file reached through a link",
        validator.Validate(Path.Combine(link, "precious.txt")) == CleanupSafetyDecision.BlockedReparsePoint);
    Check("must refuse the link itself", validator.Validate(link) == CleanupSafetyDecision.BlockedReparsePoint);
    Check("a folder containing a link isn't empty", !EmptyFolderEnumerator.IsFullyEmpty(new DirectoryInfo(lab)));

    new CleanupExecutor(validator).Execute(new[] { Path.Combine(link, "precious.txt"), link, lab });
    Check("a file behind a link must survive a clean-up", File.Exists(precious));
}

void CheckAgeRules()
{
    var old = MakeFile(Path.Combine(lab, "age", "old.tmp"), 30);
    var recent = MakeFile(Path.Combine(lab, "age", "recent.tmp"), 2);
    var unzippedToday = MakeFile(Path.Combine(lab, "age", "unzipped-today.tmp"), 30);
    File.SetCreationTime(unzippedToday, DateTime.Now);

    var found = JunkFileEnumerator.FindJunkFiles().Select(file => file.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);

    Check("an old temporary file is found", found.Contains(old));
    Check("a recent temporary file isn't", !found.Contains(recent));
    Check("nor is an old-looking file that only just arrived", !found.Contains(unzippedToday));
    Check("nothing is ever found inside Windows",
        !found.Any(path => path.StartsWith(Folder(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase)));
}

// Apps can leave gigabytes behind in a day or two, so waiting a week isn't always needed.
void CheckAbandonedFiles()
{
    var left = MakeFile(Path.Combine(quiet, "update.msi"), 2);
    var leftDeeper = MakeFile(Path.Combine(quiet, "files", "more.dll"), 3);
    var besideNew = MakeFile(Path.Combine(busy, "files", "two-days.tmp"), 2);
    var oldBesideNew = MakeFile(Path.Combine(busy, "files", "month.tmp"), 30);
    var brandNew = MakeFile(Path.Combine(busy, "new.tmp"), 0);

    HashSet<string> Find(DateTime signedIn) =>
        JunkFileEnumerator.FindJunkFiles(signedIn).Select(file => file.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);

    var found = Find(signedIn: DateTime.Now.AddHours(-1));
    Check("files left behind before signing in are found within days", found.Contains(left) && found.Contains(leftDeeper));
    Check("a file isn't when something else in its folder is new", !found.Contains(besideNew) && !found.Contains(brandNew));
    Check("a file untouched for a week always is", found.Contains(oldBesideNew));

    found = Find(signedIn: DateTime.Now.AddDays(-5));
    Check("a file made since signing in may belong to an open app", !found.Contains(left) && !found.Contains(leftDeeper));

    File.SetLastWriteTime(left, DateTime.Now.AddHours(-12));
    found = Find(signedIn: DateTime.Now);
    Check("signing in again doesn't make today's files leftovers", !found.Contains(left) && !found.Contains(leftDeeper));

    Check("the time of signing in is before this program started", ProcessQuery.GetSignInTime() is { } time && time <= Process.GetCurrentProcess().StartTime);
}

void CheckRemoval()
{
    var old = MakeFile(Path.Combine(lab, "remove", "old.tmp"), 30);
    var locked = MakeFile(Path.Combine(lab, "remove", "locked.tmp"), 30);
    var full = Path.GetDirectoryName(MakeFile(Path.Combine(lab, "remove", "full", "keep.txt"), 30))!;
    var empty = Directory.CreateDirectory(Path.Combine(lab, "remove", "empty", "nested")).Parent!.FullName;

    using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
    {
        var report = new CleanupExecutor(new CleanupSafetyValidator(CleanupFolders.All())).Execute(new[] { old, locked, full, empty });
        Check("the report matches what happened", report is { DeletedCount: 2, SkippedCount: 2, FailedCount: 0 });
    }

    Check("an old temporary file is removed", !File.Exists(old));
    Check("an empty folder is removed", !Directory.Exists(empty));
    Check("a file in use is left alone", File.Exists(locked));
    Check("a folder with something in it is left alone", File.Exists(Path.Combine(full, "keep.txt")));
}

void CheckRunningPrograms()
{
    var windows = Folder(Environment.SpecialFolder.Windows) + Path.DirectorySeparatorChar;
    var ownSession = Process.GetCurrentProcess().SessionId;

    foreach (var process in Process.GetProcesses())
    {
        using (process)
        {
            try
            {
                var path = ProcessQuery.GetPath(process.Id);
                var isNeeded = process.SessionId != ownSession
                    || ProcessQuery.IsCritical(process.Id) != false
                    || path == null
                    || path.StartsWith(windows, StringComparison.OrdinalIgnoreCase);

                if (isNeeded) Check($"{process.ProcessName} must be protected", SystemProcessGuard.Check(process) != ProtectionReason.None);
            }
            catch (InvalidOperationException)
            {
                // It closed while we were looking.
            }
        }
    }

    Check("this program never offers to close itself", SystemProcessGuard.Check(Process.GetCurrentProcess()) != ProtectionReason.None);

    foreach (var candidate in BackgroundProcessSampler.GetCandidateProcesses())
    {
        Check($"{candidate.ProcessName} must not be offered while it's protected", SystemProcessGuard.Check(candidate) == ProtectionReason.None);
    }
}

void CheckClosingPrograms()
{
    // A real Windows program that we started ourselves, so nothing is lost if this check ever fails.
    using (var windowsProgram = Process.Start(new ProcessStartInfo(SystemTools.Resolve("ping.exe"), "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!)
    {
        var result = GracefulProcessTerminator.Close(windowsProgram.Id, "ping", allowForceKill: true);
        Check("a Windows program can't be closed, even by force", result.Outcome == ProcessCloseOutcome.Protected && !windowsProgram.HasExited);
        windowsProgram.Kill();
    }

    using var helper = StartHelper();
    var name = helper.ProcessName;
    var started = helper.StartTime.ToUniversalTime();

    GracefulProcessTerminator.Close(helper.Id, name, allowForceKill: true, startedUtc: started.AddMinutes(-5));
    Check("a different program that was given the same id isn't closed", !helper.HasExited);

    Check("an app isn't forced to close without permission",
        GracefulProcessTerminator.Close(helper.Id, name, allowForceKill: false, startedUtc: started).Outcome == ProcessCloseOutcome.LeftRunning && !helper.HasExited);

    GracefulProcessTerminator.Close(helper.Id, name, allowForceKill: true, startedUtc: started);
    Check("an ordinary app can be closed", helper.WaitForExit(5000));
}

void CheckProgramNames()
{
    foreach (var (details, expected) in new[]
    {
        ("Microsoft Corporation | Microsoft® Windows® Operating System | Host Process", ProtectionReason.Windows),
        ("Quick Heal Technologies Ltd. | Quick Heal Total Security", ProtectionReason.Security),
        ("Malwarebytes | Malwarebytes Tray Application", ProtectionReason.Security),
        ("NV Access | NVDA", ProtectionReason.Accessibility),
        ("Oracle and/or its affiliates | Oracle VirtualBox", ProtectionReason.VirtualMachine),
        ("NVIDIA Corporation | NVIDIA Container", ProtectionReason.Hardware),
        ("HP Inc. | HP Hotkey Support", ProtectionReason.Hardware),
        (@" |  |  | nvcontainer.exe |  | NVIDIA Corporation\NvContainer", ProtectionReason.Hardware),
        (" |  |  | MSIAfterburner.exe | MICRO-STAR INTERNATIONAL CO., LTD.", ProtectionReason.Hardware),
        (@" |  |  | GameInputRawInputProxy.exe | Microsoft Corporation | Microsoft GameInput\x64", ProtectionReason.Windows),
        ("Microsoft Corporation | Microsoft Edge WebView2", ProtectionReason.Windows),
        ("Nord Security | NordVPN", ProtectionReason.Security),
        ("Adobe Inc. | Adobe Creative Cloud", ProtectionReason.None),
        ("Discord Inc. | Discord", ProtectionReason.None),
        ("Example | Intelligent standby list cleaner", ProtectionReason.None),
        ("The PHP Group | PHP", ProtectionReason.None)
    })
    {
        Check($"'{details}' should be {expected}", ProtectedSoftware.ClassifyDetails(details) == expected);
    }

    Check("a program we can't find counts as protected", ProtectedSoftware.Classify(@"C:\does\not\exist.exe") == ProtectionReason.Unidentified);
    Check("a program that doesn't say who made it counts as protected",
        ProtectedSoftware.Classify(MakeFile(Path.Combine(lab, "nameless.exe"), 30)) == ProtectionReason.Unidentified);
    Check("a program with no known location counts as protected", ProtectedSoftware.Classify(null) == ProtectionReason.Unidentified);
}

void CheckStartUp()
{
    const string Run = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    var validator = new StartupSafetyValidator();
    var ordinaryApp = Environment.ProcessPath!;
    var notepad = Path.Combine(Folder(Environment.SpecialFolder.System), "notepad.exe");

    StartupSafetyDecision Validate(string keyPath, string? program) => validator.Validate(new StartupCandidate
    {
        Source = StartupSource.RunKey, RegistryHive = "HKCU", RegistryKeyPath = keyPath, Identifier = "x", ProgramPath = program
    });

    Check("an ordinary start-up app can be switched off", Validate(Run, ordinaryApp) == StartupSafetyDecision.Approved);
    Check("a Windows start-up program can't", Validate(Run, notepad) != StartupSafetyDecision.Approved);
    Check("an unknown start-up program can't", Validate(Run, null) != StartupSafetyDecision.Approved);
    Check("an unfinished installation can't", Validate(Run + "Once", ordinaryApp) != StartupSafetyDecision.Approved);

    foreach (var task in new[] { @"\Microsoft\Windows\Defrag\ScheduledDefrag", @"\Microsoft\Office\Office Automatic Updates" })
    {
        Check($"the scheduled task {task} can't",
            validator.Validate(new StartupCandidate { Source = StartupSource.ScheduledTask, Identifier = task }) != StartupSafetyDecision.Approved);
    }

    Check("a quoted command is understood", StartupTarget.FromCommand($"\"{notepad}\" --hidden") == notepad);
    Check("an unquoted command with spaces is understood",
        StartupTarget.FromCommand(MakeFile(Path.Combine(lab, "My App", "app.exe"), 1) + " --hidden") == Path.Combine(lab, "My App", "app.exe"));
    Check("a bare program name is treated as unknown", StartupTarget.FromCommand("notepad.exe") == null);

    var entry = new StartupCandidate
    {
        Source = StartupSource.RunKey, RegistryHive = "HKCU", RegistryKeyPath = Run, Identifier = "UtilitySuite.SafetyChecks"
    };
    try
    {
        Check("start-up apps are on unless switched off", StartupSwitch.IsOn(entry));
        StartupSwitch.Set(entry, on: false);
        Check("switching off works", !StartupSwitch.IsOn(entry));
        StartupSwitch.Set(entry, on: true);
        Check("switching back on works", StartupSwitch.IsOn(entry));
    }
    finally
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", writable: true);
        key?.DeleteValue(entry.Identifier, throwOnMissingValue: false);
    }
}

void CheckBuiltInApps()
{
    var validator = new DebloatSafetyValidator();
    DebloatSafetyDecision Validate(string name, bool isSystem = false) =>
        validator.Validate(new AppxPackageInfo { Name = name, IsSystemComponent = isSystem });

    Check("Solitaire can be removed", Validate("Microsoft.MicrosoftSolitaireCollection") == DebloatSafetyDecision.Approved);
    Check("but not if Windows marks it as required", Validate("Microsoft.MicrosoftSolitaireCollection", isSystem: true) != DebloatSafetyDecision.Approved);

    foreach (var name in new[]
    {
        "Microsoft.WindowsStore", "Microsoft.SecHealthUI", "Microsoft.Photos", "Microsoft.GetHelp", "Microsoft.ZuneMusic",
        "Microsoft.XboxIdentityProvider", "Microsoft.XboxGamingOverlay", "Microsoft.Windows.ShellExperienceHost", "Some.Unknown.App"
    })
    {
        Check($"{name} can't be removed", Validate(name) != DebloatSafetyDecision.Approved);
    }
}

void CheckWindowsTools()
{
    var system = Folder(Environment.SpecialFolder.System) + Path.DirectorySeparatorChar;
    foreach (var tool in new[] { "powershell.exe", "dism.exe", "sfc.exe", "sc.exe", "schtasks.exe" })
    {
        Check($"{tool} is always taken from Windows itself", SystemTools.Resolve(tool).StartsWith(system, StringComparison.OrdinalIgnoreCase));
    }

    var refused = false;
    try { RecycleBin.Send(Path.Combine(lab, "*")); }
    catch (ArgumentException) { refused = true; }
    Check("the Recycle Bin helper refuses wildcards", refused);
}
