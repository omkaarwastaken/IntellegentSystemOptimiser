using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using Microsoft.Win32;
using UtilitySuite.Services;

namespace UtilitySuite.Remote;

// Switches "Let another PC look after this one" on and off.
//
// Windows asks for permission once, for InstallAsAdministrator. It copies the app to Program Files and only ever runs
// that copy, because other programs can't change it there. Running the downloaded one with Windows' permission would let
// any program swap it and take that permission for itself.
public static class HelperSetup
{
    public const string Command = "--helper";
    public const string AdministratorCommand = "--helper-setup";

    private const string RuleName = "Utility Suite helper";
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "Utility Suite helper";

    // Parts of Windows' display system that the downloaded app needs beside it. See Packaging\New-Package.ps1.
    private static readonly string[] DisplayParts =
    [
        "D3DCompiler_47_cor3.dll", "PenImc_cor3.dll", "PresentationNative_cor3.dll", "vcruntime140_cor3.dll", "wpfgfx_cor3.dll"
    ];

    public static string InstallFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Utility Suite");

    private static string InstalledApp => Path.Combine(InstallFolder, "UtilitySuite.exe");

    private static string ProblemFile => Path.Combine(InstallFolder, "last problem.txt");

    public static bool IsOn
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunName) is string && File.Exists(InstalledApp);
        }
    }

    // The helper stays on the version it was switched on with.
    public static bool IsOutOfDate => IsOn
        && !Environment.ProcessPath!.Equals(InstalledApp, StringComparison.OrdinalIgnoreCase)
        && FileVersionInfo.GetVersionInfo(InstalledApp).FileVersion != FileVersionInfo.GetVersionInfo(Environment.ProcessPath!).FileVersion;

    // Also puts this version in place of an older one. The PCs that were added stay added.
    public static async Task<PermissionResult> SwitchOnAsync()
    {
        var isUpdate = IsOn;
        HelperSignals.Stop(); // it can't be replaced while it's running

        var result = await Elevation.RunAsync(AdministratorCommand, "on", CurrentUser());
        if (result != PermissionResult.Done)
        {
            if (isUpdate) StartHelper(); // carry on with the old one
            return result;
        }

        using (var key = Registry.CurrentUser.CreateSubKey(RunKey)) key.SetValue(RunName, $"\"{InstalledApp}\" {Command}");
        StartHelper();
        if (!isUpdate) HelperSignals.ShowWindow();
        return PermissionResult.Done;
    }

    // It's off as soon as this is called. The result says whether the parts in Program Files could be removed too.
    public static async Task<PermissionResult> SwitchOffAsync()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)) key?.DeleteValue(RunName, throwOnMissingValue: false);
        RemoteStore.ForThisUser.ForbidAll();
        HelperSignals.Stop();

        return await Elevation.RunAsync(AdministratorCommand, "off", CurrentUser());
    }

    // Does nothing if it's already running.
    public static void StartHelper()
    {
        if (File.Exists(InstalledApp)) Process.Start(new ProcessStartInfo(InstalledApp, Command) { UseShellExecute = false, WorkingDirectory = InstallFolder })?.Dispose();
    }

    // What went wrong the last time, for someone who's helping the user.
    public static string? LastProblem
    {
        get
        {
            try { return File.ReadAllText(ProblemFile); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
    }

    // Runs in the administrator copy of the app. Returns whether it worked.
    public static bool ApplyAsAdministrator(string[] arguments)
    {
        if (arguments is not [AdministratorCommand, "on" or "off", var userText]) return false;

        try
        {
            if (arguments[1] == "on") InstallAsAdministrator(new SecurityIdentifier(userText));
            else RemoveAsAdministrator();
            return true;
        }
        catch (Exception ex)
        {
            try
            {
                Directory.CreateDirectory(InstallFolder);
                File.WriteAllText(ProblemFile, ex.ToString());
            }
            catch (Exception nested) when (nested is IOException or UnauthorizedAccessException)
            {
                // Nowhere to note it.
            }

            return false;
        }
    }

    public static void InstallAsAdministrator(SecurityIdentifier user)
    {
        Directory.CreateDirectory(InstallFolder);
        File.Delete(ProblemFile);
        foreach (var file in FilesToInstall()) Retry(() => File.Copy(file, Path.Combine(InstallFolder, Path.GetFileName(file)), overwrite: true));

        // In a developer's build the app can have another name, for example when it's part of the tests.
        if (!File.Exists(InstalledApp)) throw new FileNotFoundException("The app couldn't be copied.", InstalledApp);

        OpenFirewall();
        RegisterTask(user);
    }

    public static void RemoveAsAdministrator()
    {
        dynamic tasks = Create("Schedule.Service");
        tasks.Connect();
        Ignore(() => tasks.GetFolder(@"\").GetTask(AdministratorJobs.TaskName).Stop(0));
        Ignore(() => tasks.GetFolder(@"\").DeleteTask(AdministratorJobs.TaskName, 0));
        CloseFirewall();

        // The helper may need a moment to close.
        Retry(() =>
        {
            if (Directory.Exists(InstallFolder)) Directory.Delete(InstallFolder, recursive: true);
        });
    }

    // Only the app's own files. Its folder may be Downloads, with all sorts of other things in it.
    public static List<string> FilesToInstall()
    {
        var folder = AppContext.BaseDirectory;

        // The download is one program file and the display parts. A developer's build is a folder of its own.
#pragma warning disable IL3000 // The location is empty in the download. That's how we know.
        var isDownload = string.IsNullOrEmpty(typeof(HelperSetup).Assembly.Location);
#pragma warning restore IL3000
        return isDownload
            ? DisplayParts.Select(name => Path.Combine(folder, name)).Prepend(Environment.ProcessPath!).ToList()
            : new[] { "*.exe", "*.dll", "*.json" }.SelectMany(pattern => Directory.GetFiles(folder, pattern)).ToList();
    }

    public static string TaskXml(SecurityIdentifier user, string program) => $"""
        <?xml version="1.0"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo>
            <Description>Lets a PC you chose repair Windows and change shared start-up apps on this one. Switch it off in Utility Suite, under My PCs.</Description>
          </RegistrationInfo>
          <Principals>
            <Principal id="Windows"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <ExecutionTimeLimit>PT6H</ExecutionTimeLimit>
          </Settings>
          <Actions Context="Windows">
            <Exec><Command>{SecurityElement.Escape(program)}</Command><Arguments>{AdministratorJobs.Command} {user.Value}</Arguments></Exec>
          </Actions>
        </Task>
        """;

    // Windows and administrators may change the task. The user who agreed may only see it and start it.
    public static string TaskAccess(SecurityIdentifier user) => $"O:BAG:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;{user.Value})";

    private static void RegisterTask(SecurityIdentifier user)
    {
        const int CreateOrUpdate = 6;
        const int AsService = 5;

        dynamic tasks = Create("Schedule.Service");
        tasks.Connect();
        tasks.GetFolder(@"\").RegisterTask(AdministratorJobs.TaskName, TaskXml(user, InstalledApp), CreateOrUpdate, "SYSTEM", null, AsService, TaskAccess(user));
    }

    // Lets PCs on the same network, and only those, reach the copy in Program Files, and only on our own port.
    private static void OpenFirewall()
    {
        const int Tcp = 6, Udp = 17, Inbound = 1, Allow = 1, EveryKindOfNetwork = int.MaxValue;

        CloseFirewall();
        dynamic firewall = Create("HNetCfg.FwPolicy2");
        foreach (var protocol in new[] { Tcp, Udp })
        {
            dynamic rule = Create("HNetCfg.FWRule");
            rule.Name = RuleName;
            rule.Description = "Lets the PCs you chose look after this one. Switch it off in Utility Suite, under My PCs.";
            rule.ApplicationName = InstalledApp;
            rule.Protocol = protocol;
            rule.LocalPorts = RemoteStore.DefaultPort.ToString();
            rule.RemoteAddresses = "LocalSubnet";
            rule.Direction = Inbound;
            rule.Action = Allow;
            rule.Profiles = EveryKindOfNetwork; // Windows calls most home Wi-Fi "public"
            rule.Enabled = true;
            firewall.Rules.Add(rule);
        }
    }

    private static void CloseFirewall()
    {
        dynamic firewall = Create("HNetCfg.FwPolicy2");
        for (var i = 0; i < 10 && Exists(firewall.Rules); i++) firewall.Rules.Remove(RuleName); // takes away one at a time

        static bool Exists(dynamic rules)
        {
            try { return rules.Item(RuleName) != null; }
            catch (Exception ex) when (ex is FileNotFoundException or COMException) { return false; }
        }
    }

    private static dynamic Create(string name) => Activator.CreateInstance(Type.GetTypeFromProgID(name, throwOnError: true)!)!;

    private static void Ignore(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is COMException or IOException) { /* it wasn't there */ }
    }

    private static void Retry(Action action)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 20)
            {
                Thread.Sleep(500);
            }
        }
    }

    private static string CurrentUser()
    {
        using var me = WindowsIdentity.GetCurrent();
        return me.User!.Value;
    }
}

// How the app and its helper, which are separate programs, get each other's attention.
public static class HelperSignals
{
    private const string ShowName = @"Local\UtilitySuite.Helper.Show";
    private const string StopName = @"Local\UtilitySuite.Helper.Stop";

    public static void ShowWindow() => Signal(ShowName, TimeSpan.FromSeconds(10));

    public static void Stop() => Signal(StopName, TimeSpan.Zero);

    // Called by the helper. The actions run on another thread.
    public static void Listen(Action show, Action stop)
    {
        ThreadPool.RegisterWaitForSingleObject(new EventWaitHandle(false, EventResetMode.AutoReset, ShowName), (_, _) => show(), null, Timeout.Infinite, executeOnlyOnce: false);
        ThreadPool.RegisterWaitForSingleObject(new EventWaitHandle(false, EventResetMode.AutoReset, StopName), (_, _) => stop(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    private static void Signal(string name, TimeSpan wait)
    {
        // It may still be starting.
        var until = DateTime.UtcNow + wait;
        do
        {
            if (EventWaitHandle.TryOpenExisting(name, out var signal))
            {
                using (signal) signal.Set();
                return;
            }

            if (wait > TimeSpan.Zero) Thread.Sleep(100);
        }
        while (DateTime.UtcNow < until);
    }
}
