using System.Net;
using UtilitySuite.Remote;
using UtilitySuite.Services;

// A made-up PC, so that looking after another PC can be tried on just one. Nothing real is looked at or changed.
// To try the screens with it, run the checks program with --pretend-pc, then add it under My PCs in the app.
public sealed class PretendPc : Pc
{
    private readonly List<PersonalFile> _files;
    private readonly List<StartUpApp> _startUp;
    private readonly List<BackgroundApp> _background;
    private readonly List<ExtraApp> _extras;
    private List<string> _leftovers;

    public PretendPc()
    {
        _leftovers = Enumerable.Range(1, 1200).Select(i => $@"C:\Users\Pretend\AppData\Local\Temp\leftover-{i}.tmp").ToList();
        _files =
        [
            new() { Name = "holiday (1).zip", Description = "Exact copy of \"holiday.zip\"", Detail = "820 MB", FilePath = @"C:\Users\Pretend\Downloads\holiday (1).zip", Size = 820L << 20, KeptCopy = @"C:\Users\Pretend\Downloads\holiday.zip" },
            new() { Name = "setup.exe", Description = "Saved or changed 7 months ago", Detail = "140 MB", FilePath = @"C:\Users\Pretend\Downloads\setup.exe", Size = 140L << 20 }
        ];
        _startUp = Enumerable.Range(1, 5).Select(i => new StartUpApp { Name = $"Start-up app {i}", Description = "Made by Example", IsOn = true }).ToList();
        _background =
        [
            new() { Name = "Chat", Description = "Made by Example", Detail = "600 MB of memory", MemoryBytes = 600L << 20 },
            new() { Name = "Stubborn", Description = "Maker unknown", Detail = "40 MB of memory", MemoryBytes = 40L << 20, Warning = "We couldn't confirm who made this. If you don't recognise it, run a virus scan." }
        ];
        _extras = [new() { Name = "Solitaire Collection", Description = "Card games" }, new() { Name = "Weather", Description = "Weather forecasts" }];
    }

    public override string Name => "Pretend PC";

    public override bool IsThisPc => false;

    // How long each job takes.
    public TimeSpan Delay { get; init; }

    // What was really asked of this PC, in order.
    public List<string> Done { get; } = [];

    public TaskCompletionSource? HoldRepair { get; set; }

    public override async Task<CleanUpScan> ScanCleanUpAsync()
    {
        await Task.Delay(Delay);
        return new CleanUpScan(_leftovers, _leftovers.Count * 400_000L, _files.ToList());
    }

    public override async Task<CleanUpResult> CleanUpAsync(CleanUpScan scan, bool leftovers, IReadOnlyList<PersonalFile> files)
    {
        await Task.Delay(Delay);
        var count = leftovers ? scan.LeftoverPaths.Count : 0;
        Note($"clean {(leftovers ? "leftovers" : "nothing")} {string.Join(",", files.Select(file => file.FilePath))}");
        if (leftovers) _leftovers = [];
        foreach (var file in files) _files.Remove(file);
        return new CleanUpResult(Math.Max(0, count - 3), count * 400_000L, files.Count, files.Sum(file => file.Size), Math.Min(3, count));
    }

    public override async Task<StartUpScan> ScanStartUpAsync()
    {
        await Task.Delay(Delay);
        return new StartUpScan(_startUp, 2);
    }

    public override Task<PermissionResult> SetStartUpAsync(StartUpApp app, bool on)
    {
        Note($"start-up {app.Name} {on}");
        app.IsOn = on;
        return Task.FromResult(PermissionResult.Done);
    }

    public override async Task<List<BackgroundApp>> ScanBackgroundAppsAsync()
    {
        await Task.Delay(Delay * 2);
        return _background.ToList();
    }

    public override async Task<List<BackgroundApp>> CloseAppsAsync(IReadOnlyList<BackgroundApp> apps, bool force)
    {
        await Task.Delay(Delay);
        Note($"close {string.Join(",", apps.Select(app => app.Name))} {force}");
        var running = apps.Where(app => app.Name == "Stubborn" && !force).ToList();
        _background.RemoveAll(app => apps.Contains(app) && !running.Contains(app));
        return running;
    }

    public override Task<List<ExtraApp>> ScanExtraAppsAsync() => Task.FromResult(_extras.ToList());

    public override async Task<List<ExtraApp>> RemoveAppsAsync(IReadOnlyList<ExtraApp> apps)
    {
        await Task.Delay(Delay);
        Note($"remove {string.Join(",", apps.Select(app => app.Name))}");
        _extras.RemoveAll(apps.Contains);
        return [];
    }

    public override Task<List<HealthItem>> CheckHealthAsync() => Task.FromResult<List<HealthItem>>(
    [
        new("Storage space", HealthLevel.LookAt, "9.1 GB free out of 237.0 GB. Windows can slow down when space is this low. Try \"Free up space\"."),
        new("Hard drive", HealthLevel.Good, "Windows reports no problems.")
    ]);

    public override Task<DeviceUpdates> CheckDeviceUpdatesAsync() =>
        Task.FromResult(new DeviceUpdates(new HealthItem("Device updates", HealthLevel.Good, "Windows Update has no device updates waiting for you."), false));

    public override async Task<PermissionResult> RunRepairAsync(IProgress<string> step)
    {
        Note("repair");
        step.Report("Step 1 of 4: Saving a restore point, in case you want to go back");
        await Task.Delay(Delay * 2);
        step.Report("Step 2 of 4: Looking for damaged Windows files");
        await Task.Delay(Delay * 2);
        if (HoldRepair != null) await HoldRepair.Task;
        return PermissionResult.Done;
    }

    // Shows the helper's own window for a pretend PC, until that window's process is closed.
    public static void Show(string folder)
    {
        var screen = new Thread(() =>
        {
            var store = new RemoteStore(folder);
            store.ForbidAll(); // start afresh each time
            var app = new UtilitySuite.App
            {
                ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown,
                Open = () =>
                {
                    var host = new HelperHost(store, new PretendPc { Delay = TimeSpan.FromSeconds(2) }, IPAddress.Loopback);
                    var window = new UtilitySuite.HelperWindow(store, host);
                    window.Start();
                    window.ShowForSetUp();
                }
            };
            app.InitializeComponent();
            app.Run();
        });
        screen.SetApartmentState(ApartmentState.STA);
        screen.Start();

        Console.WriteLine("A pretend PC is running, and shows its code in a window. In Utility Suite, choose My PCs, then Add a PC.");
        Console.WriteLine("If it isn't found there, type the address 127.0.0.1. Press Ctrl+C here when you're done.");
        screen.Join();
    }

    private void Note(string what)
    {
        lock (Done) Done.Add(what);
    }
}
