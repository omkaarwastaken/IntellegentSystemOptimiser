using System.ComponentModel;
using System.Text.Json;
using UtilitySuite.Services;

namespace UtilitySuite.Remote;

// One main PC's connection to this PC. It carries out the jobs in Jobs, and nothing else.
//
// A main PC can only act on things this PC offered it: every item in a list gets a key, and a request names keys. So it
// can't point at a file or a program of its own choosing, and the usual safety checks still run before anything changes.
public sealed class HelperSession(HelperHost host, Pc pc, MessageStream messages, AllowedPc mainPc) : IDisposable
{
    private const int MostJobsAtOnce = 12;

    private readonly Dictionary<string, Dictionary<string, object>> _offers = [];
    private readonly SemaphoreSlim _jobs = new(MostJobsAtOnce);

    private volatile bool _isOver;

    private sealed class ListChangedException : Exception;

    public AllowedPc MainPc { get; } = mainPc;

    // Finishes when the main PC leaves. A job that's under way is still completed: stopping half-way would be worse.
    public async Task RunAsync()
    {
        while (await messages.ReceiveAsync(SecureLink.LargestRequest) is { } request)
        {
            await _jobs.WaitAsync();
            _ = Task.Run(() => HandleAsync(request));
        }
    }

    public void Dispose()
    {
        _isOver = true;
        messages.Dispose();
    }

    // Someone here may disconnect the main PC while a change is waiting for its turn. Then it isn't started any more.
    private Task<T> ChangeAsync<T>(string activity, Func<Task<T>> change) =>
        host.ChangeAsync(activity, () => _isOver ? throw new OperationCanceledException() : change());

    private async Task HandleAsync(Message request)
    {
        try
        {
            await messages.SendAsync(await AnswerAsync(request));
        }
        catch
        {
            // The main PC has gone. It finds out how things stand when it looks again.
        }
        finally
        {
            _jobs.Release();
        }
    }

    private async Task<Message> AnswerAsync(Message request)
    {
        try
        {
            var result = await DoAsync(request);
            return new Message(request.Id, Answers.Done, JsonSerializer.SerializeToElement(result, result.GetType()));
        }
        catch (ListChangedException)
        {
            return new Message(request.Id, Answers.Changed);
        }
        catch
        {
            return new Message(request.Id, Answers.Failed);
        }
    }

    private async Task<object> DoAsync(Message request)
    {
        switch (request.Kind)
        {
            case Jobs.State:
                return new StateReply(pc.RepairStep != null);

            case Jobs.ScanCleanUp:
            {
                var scan = await pc.ScanCleanUpAsync();
                scan.Key = Offer(Jobs.ScanCleanUp, scan.PersonalFiles, (file, key) => file.Key = key, scan);
                return scan;
            }

            case Jobs.CleanUp:
            {
                var wanted = request.Read<CleanUpRequest>();
                var scan = Find<CleanUpScan>(Jobs.ScanCleanUp, [wanted.Scan])[0];
                var files = Find<PersonalFile>(Jobs.ScanCleanUp, wanted.Files);
                return await ChangeAsync("Cleaning up files", () => pc.CleanUpAsync(scan, wanted.Leftovers, files));
            }

            case Jobs.ScanStartUp:
            {
                var scan = await pc.ScanStartUpAsync();
                Offer(Jobs.ScanStartUp, scan.Apps, (app, key) => app.Key = key);
                return scan;
            }

            case Jobs.SetStartUp:
            {
                var wanted = request.Read<SetStartUpRequest>();
                var app = Find<StartUpApp>(Jobs.ScanStartUp, [wanted.App])[0];
                return await ChangeAsync("Changing which apps open at start-up", () => pc.SetStartUpAsync(app, wanted.On));
            }

            case Jobs.ScanBackgroundApps:
            {
                var apps = await pc.ScanBackgroundAppsAsync();
                Offer(Jobs.ScanBackgroundApps, apps, (app, key) => app.Key = key);
                return apps;
            }

            case Jobs.CloseApps:
            {
                var wanted = request.Read<CloseAppsRequest>();
                var apps = Find<BackgroundApp>(Jobs.ScanBackgroundApps, wanted.Apps);
                var running = await ChangeAsync("Closing unused apps", () => pc.CloseAppsAsync(apps, wanted.Force));
                return running.Select(app => app.Key).ToArray();
            }

            case Jobs.ScanExtraApps:
            {
                var apps = await pc.ScanExtraAppsAsync();
                Offer(Jobs.ScanExtraApps, apps, (app, key) => app.Key = key);
                return apps;
            }

            case Jobs.RemoveApps:
            {
                var wanted = request.Read<RemoveAppsRequest>();
                var apps = Find<ExtraApp>(Jobs.ScanExtraApps, wanted.Apps);
                var failed = await ChangeAsync("Removing apps", () => pc.RemoveAppsAsync(apps));
                return failed.Select(app => app.Key).ToArray();
            }

            case Jobs.CheckHealth:
                return await pc.CheckHealthAsync();

            case Jobs.CheckDeviceUpdates:
                return await pc.CheckDeviceUpdatesAsync();

            case Jobs.Repair:
                return await RepairAsync(request.Id);

            default:
                throw new NotSupportedException();
        }
    }

    // Starts a repair, or joins the one that's running.
    private async Task<PermissionResult> RepairAsync(int id)
    {
        if (_isOver) throw new OperationCanceledException();

        string? sent = null;
        void Tell(object? sender, PropertyChangedEventArgs? e)
        {
            if (pc.RepairStep is not { } step || step == sent) return;
            sent = step;
            _ = TellAsync(id, step);
        }

        pc.PropertyChanged += Tell;
        try
        {
            var repair = pc.RepairAsync();
            Tell(null, null);
            await repair;
            return pc.LastRepair ?? PermissionResult.Failed;
        }
        finally
        {
            pc.PropertyChanged -= Tell;
        }
    }

    private async Task TellAsync(int id, string step)
    {
        try { await messages.SendAsync(Message.With(id, Answers.Progress, step)); }
        catch { /* gone; the repair carries on */ }
    }

    // Remembers a list that's about to be sent, in place of the last one of its kind. Returns the key of the whole list.
    private string Offer<T>(string job, IReadOnlyList<T> items, Action<T, string> setKey, object? whole = null) where T : class
    {
        // Random, so a key from an earlier list or connection can never mean something else now.
        var list = Guid.NewGuid().ToString("N");
        var offer = new Dictionary<string, object>();
        if (whole != null) offer[list] = whole;

        for (var i = 0; i < items.Count; i++)
        {
            var key = $"{list}:{i}";
            setKey(items[i], key);
            offer[key] = items[i];
        }

        lock (_offers) _offers[job] = offer;
        return list;
    }

    private List<T> Find<T>(string job, IReadOnlyList<string>? keys) where T : class
    {
        lock (_offers)
        {
            if (keys == null || !_offers.TryGetValue(job, out var offer)) throw new ListChangedException();
            return keys.Distinct().Select(key => key != null && offer.TryGetValue(key, out var item) && item is T wanted ? wanted : throw new ListChangedException()).ToList();
        }
    }
}
