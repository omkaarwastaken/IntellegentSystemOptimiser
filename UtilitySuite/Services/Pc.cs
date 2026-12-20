using System.ComponentModel;

namespace UtilitySuite.Services;

// A PC the user can work on: this one, or another one on their network. The pages only know about this class, so they
// look and behave the same for both.
public abstract class Pc : INotifyPropertyChanged
{
    private static readonly Area[] Areas = Enum.GetValues<Area>();

    private readonly HashSet<Area> _checking = [];
    private readonly HashSet<Area> _failed = [];
    private string? _activity;
    private string? _lastMessage;
    private string? _repairStep;
    private Task? _repair;

    public abstract string Name { get; }

    public abstract bool IsThisPc { get; }

    public PcCheck Results { get; } = new();

    public bool IsChecking => _checking.Count > 0;

    // What is being changed on this PC right now, or null.
    public string? Activity
    {
        get => _activity;
        set { _activity = value; RaiseChanged(); }
    }

    // How the last thing the user asked for turned out.
    public string? LastMessage
    {
        get => _lastMessage;
        set { _lastMessage = value; RaiseChanged(); }
    }

    // Where a repair of Windows has got to, or null if none is running.
    public string? RepairStep
    {
        get => _repairStep;
        private set { _repairStep = value; RaiseChanged(); }
    }

    public PermissionResult? LastRepair { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public abstract Task<CleanUpScan> ScanCleanUpAsync();

    public abstract Task<CleanUpResult> CleanUpAsync(CleanUpScan scan, bool leftovers, IReadOnlyList<PersonalFile> files);

    public abstract Task<StartUpScan> ScanStartUpAsync();

    public abstract Task<PermissionResult> SetStartUpAsync(StartUpApp app, bool on);

    public abstract Task<List<BackgroundApp>> ScanBackgroundAppsAsync();

    // Returns the apps that are still running afterwards.
    public abstract Task<List<BackgroundApp>> CloseAppsAsync(IReadOnlyList<BackgroundApp> apps, bool force);

    public abstract Task<List<ExtraApp>> ScanExtraAppsAsync();

    // Returns the apps that couldn't be removed.
    public abstract Task<List<ExtraApp>> RemoveAppsAsync(IReadOnlyList<ExtraApp> apps);

    public abstract Task<List<HealthItem>> CheckHealthAsync();

    public abstract Task<DeviceUpdates> CheckDeviceUpdatesAsync();

    // Use RepairAsync, which also keeps track of where it has got to.
    public abstract Task<PermissionResult> RunRepairAsync(IProgress<string> step);

    // Asking again while a repair is running gives the same one, not a second.
    public Task RepairAsync()
    {
        lock (_checking) return _repair is { IsCompleted: false } ? _repair : _repair = StartRepairAsync();
    }

    private async Task StartRepairAsync()
    {
        LastRepair = null;
        RepairStep = "Starting…";

        // Nothing may arrive after the end and make it look as if the repair were still going.
        var running = true;
        try
        {
            LastRepair = await RunRepairAsync(new InOrder(step => { if (running) RepairStep = step; }));
        }
        catch (Exception ex)
        {
            LastRepair = PermissionResult.Failed;
            LastMessage = ex is PcException ? ex.Message : "The repair didn't finish.";
        }
        finally
        {
            running = false;
            RepairStep = null;
        }
    }

    // Only looks. One part that can't be checked doesn't stop the others.
    public async Task CheckAsync()
    {
        if (IsChecking) return;

        _failed.Clear();
        foreach (var area in Areas) _checking.Add(area);
        LastMessage = null;

        await Task.WhenAll(
            CheckAsync(Area.CleanUp, async () => Results.CleanUp = await ScanCleanUpAsync()),
            CheckAsync(Area.StartUp, async () => Results.StartUp = await ScanStartUpAsync()),
            CheckAsync(Area.BackgroundApps, async () => Results.BackgroundApps = await ScanBackgroundAppsAsync()),
            CheckAsync(Area.ExtraApps, async () => Results.ExtraApps = await ScanExtraAppsAsync()),
            CheckAsync(Area.Health, async () => Results.Health = await CheckHealthAsync()));
    }

    // What to tell the user about one part of this PC. Null if it hasn't been checked yet.
    public Finding? Look(Area area)
    {
        if (_checking.Contains(area)) return new Finding(CardState.Checking, "");
        if (_failed.Contains(area)) return new Finding(CardState.Unknown, "Something got in the way. Click to try again.");
        return Findings.For(area, Results);
    }

    public int WorthALook => Areas.Count(area => Look(area)?.State == CardState.LookAt);

    public bool IsFullyChecked => Areas.All(area => Look(area) is { State: not (CardState.Checking or CardState.Unknown) });

    public bool IsUnchecked => Areas.All(area => Look(area) == null);

    protected void RaiseChanged() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); // null = everything

    // Once the user has looked at something on its own page, an earlier failure to check it no longer matters.
    public void Refreshed(Area area)
    {
        _failed.Remove(area);
        RaiseChanged();
    }

    protected void ForgetResults()
    {
        Results.Clear();
        _failed.Clear();
        RaiseChanged();
    }

    private async Task CheckAsync(Area area, Func<Task> check)
    {
        try
        {
            await check();
        }
        catch
        {
            _failed.Add(area);
        }
        finally
        {
            _checking.Remove(area);
            RaiseChanged();
        }
    }
}

// Passes steps on one after the other, on the screen's own thread if there is one. (.NET's own Progress class can mix up
// the order when there's no screen, as in the helper.)
file sealed class InOrder(Action<string> show) : IProgress<string>
{
    private readonly SynchronizationContext? _screen = SynchronizationContext.Current;

    public void Report(string step)
    {
        if (_screen == null) show(step);
        else _screen.Post(_ => show(step), null);
    }
}

// Something about another PC went wrong in a way the user can be told about as it is.
public sealed class PcException(string message) : Exception(message);

// The PC this app is running on.
public class ThisPc : Pc
{
    public static ThisPc Current { get; } = new();

    public override string Name => "This PC";

    public override bool IsThisPc => true;

    public override Task<CleanUpScan> ScanCleanUpAsync() => Task.Run(CleanUpService.Scan);

    public override Task<CleanUpResult> CleanUpAsync(CleanUpScan scan, bool leftovers, IReadOnlyList<PersonalFile> files) =>
        Task.Run(() => CleanUpService.CleanUp(leftovers ? scan.LeftoverPaths : [], files));

    public override Task<StartUpScan> ScanStartUpAsync() => Task.Run(() => StartUpService.Scan());

    public override Task<PermissionResult> SetStartUpAsync(StartUpApp app, bool on) => StartUpService.SetAsync(app, on);

    public override Task<List<BackgroundApp>> ScanBackgroundAppsAsync() => Task.Run(BackgroundAppsService.Scan);

    public override Task<List<BackgroundApp>> CloseAppsAsync(IReadOnlyList<BackgroundApp> apps, bool force) =>
        Task.Run(() => BackgroundAppsService.Close(apps, force));

    public override Task<List<ExtraApp>> ScanExtraAppsAsync() => Task.Run(ExtraAppsService.Scan);

    public override Task<List<ExtraApp>> RemoveAppsAsync(IReadOnlyList<ExtraApp> apps) => Task.Run(() => ExtraAppsService.Remove(apps));

    public override Task<List<HealthItem>> CheckHealthAsync() => Task.Run(HealthService.Check);

    public override Task<DeviceUpdates> CheckDeviceUpdatesAsync() => Task.Run(HealthService.CheckDeviceUpdates);

    // Runs in a window of its own, which shows the steps.
    public override Task<PermissionResult> RunRepairAsync(IProgress<string> step)
    {
        step.Report("Running in its own window");
        return Elevation.RunAsync(RepairWindow.AdministratorCommand);
    }
}
