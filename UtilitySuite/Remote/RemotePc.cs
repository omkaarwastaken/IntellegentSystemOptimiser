using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using UtilitySuite.Services;

namespace UtilitySuite.Remote;

// Another PC that this one looks after. It does every job by asking the helper over there, which applies that PC's own
// safety rules.
public sealed class RemotePc(RemoteStore store, SavedPc saved) : Pc
{
    private const string HowToConnect = "Check that it's switched on, signed in, and on the same network as this PC.";

    private PcConnection? _connection;
    private bool _isRemoved;

    public SavedPc Saved { get; private set; } = saved;

    public override string Name => Saved.Name;

    public override bool IsThisPc => false;

    public bool IsConnected => _connection != null;

    public bool IsConnecting { get; private set; }

    // Why it isn't connected, in words for the user.
    public string? Problem { get; private set; }

    // Adds a PC, using the code it's showing. Throws a PcException that says what to do if that doesn't work.
    public static async Task<RemotePc> PairAsync(RemoteStore store, string address, int port, string code, string? name = null, CancellationToken cancel = default)
    {
        try
        {
            var connection = await PcConnection.PairAsync(store.Identity, address, port, code, cancel);
            var saved = new SavedPc(string.IsNullOrWhiteSpace(name) ? connection.Name : RemoteStore.CleanName(name), address, port, connection.Fingerprint);
            store.Save(saved);

            var pc = new RemotePc(store, saved);
            pc.Use(connection);
            return pc;
        }
        catch (Exception ex) when (ex is RefusedException or IOException or SocketException)
        {
            throw new PcException(ex is RefusedException refused ? Explain(refused.Reason) : $"We couldn't reach that PC. {HowToConnect}");
        }
    }

    // Returns whether it's connected afterwards. If not, Problem says why.
    public async Task<bool> ConnectAsync(CancellationToken cancel = default)
    {
        if (IsConnected) return true;
        if (IsConnecting || _isRemoved) return false;

        IsConnecting = true;
        RaiseChanged();
        try
        {
            var connection = await OpenAsync(cancel);
            if (_isRemoved)
            {
                connection.Dispose();
                return false;
            }

            Use(connection);
            return true;
        }
        catch (RefusedException ex)
        {
            Problem = Explain(ex.Reason);
        }
        catch (Exception ex) when (ex is IOException or SocketException or WrongPcException)
        {
            Problem = $"Not connected. {HowToConnect}";
        }
        finally
        {
            IsConnecting = false;
            RaiseChanged();
        }

        return false;
    }

    // Stops looking after this PC.
    public void Remove()
    {
        _isRemoved = true;
        store.Remove(Saved);
        Disconnect();
    }

    public void Disconnect() => _connection?.Dispose();

    public override Task<CleanUpScan> ScanCleanUpAsync() => AskAsync<CleanUpScan>(Jobs.ScanCleanUp);

    public override Task<CleanUpResult> CleanUpAsync(CleanUpScan scan, bool leftovers, IReadOnlyList<PersonalFile> files) =>
        AskAsync<CleanUpResult>(Jobs.CleanUp, new CleanUpRequest(scan.Key, leftovers, files.Select(file => file.Key).ToArray()));

    public override Task<StartUpScan> ScanStartUpAsync() => AskAsync<StartUpScan>(Jobs.ScanStartUp);

    public override Task<PermissionResult> SetStartUpAsync(StartUpApp app, bool on) =>
        AskAsync<PermissionResult>(Jobs.SetStartUp, new SetStartUpRequest(app.Key, on));

    public override Task<List<BackgroundApp>> ScanBackgroundAppsAsync() => AskAsync<List<BackgroundApp>>(Jobs.ScanBackgroundApps);

    public override async Task<List<BackgroundApp>> CloseAppsAsync(IReadOnlyList<BackgroundApp> apps, bool force)
    {
        var running = await AskAsync<string[]>(Jobs.CloseApps, new CloseAppsRequest(apps.Select(app => app.Key).ToArray(), force));
        return apps.Where(app => running.Contains(app.Key)).ToList();
    }

    public override Task<List<ExtraApp>> ScanExtraAppsAsync() => AskAsync<List<ExtraApp>>(Jobs.ScanExtraApps);

    public override async Task<List<ExtraApp>> RemoveAppsAsync(IReadOnlyList<ExtraApp> apps)
    {
        var failed = await AskAsync<string[]>(Jobs.RemoveApps, new RemoveAppsRequest(apps.Select(app => app.Key).ToArray()));
        return apps.Where(app => failed.Contains(app.Key)).ToList();
    }

    public override Task<List<HealthItem>> CheckHealthAsync() => AskAsync<List<HealthItem>>(Jobs.CheckHealth);

    public override Task<DeviceUpdates> CheckDeviceUpdatesAsync() => AskAsync<DeviceUpdates>(Jobs.CheckDeviceUpdates);

    public override Task<PermissionResult> RunRepairAsync(IProgress<string> step) => AskAsync<PermissionResult>(Jobs.Repair, progress: step);

    private async Task<T> AskAsync<T>(string job, object? data = null, IProgress<string>? progress = null)
    {
        var connection = _connection ?? throw new PcException($"{Name} isn't connected. {HowToConnect}");

        Message answer;
        try
        {
            answer = await connection.AskAsync(job, data, progress);
        }
        catch (IOException)
        {
            throw new PcException($"We lost the connection to {Name}. It may still be finishing what you asked for. Once it's connected again, look again to see.");
        }

        if (answer.Kind == Answers.Changed) throw new PcException("This list was out of date, so nothing was done. Look again, then choose what you want.");

        try
        {
            if (answer.Kind == Answers.Done) return answer.Read<T>();
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            throw new PcException($"{Name} sent an answer we didn't understand. Make sure both PCs have the newest Utility Suite.");
        }

        throw new PcException($"That didn't work on {Name}. Please try again.");
    }

    // Where it was last time, or wherever it is now: routers hand out new addresses from time to time.
    private async Task<PcConnection> OpenAsync(CancellationToken cancel)
    {
        try
        {
            return await PcConnection.OpenAsync(store.Identity, Saved.Address, Saved.Port, Saved.Fingerprint, cancel);
        }
        catch (Exception ex) when (ex is IOException or SocketException or WrongPcException)
        {
            var found = await Discovery.FindAsync(Saved.Port, TimeSpan.FromSeconds(2), cancel);
            if (found.FirstOrDefault(pc => pc.Fingerprint == Saved.Fingerprint) is not { } there || there.Address == Saved.Address) throw;

            var connection = await PcConnection.OpenAsync(store.Identity, there.Address, Saved.Port, Saved.Fingerprint, cancel);
            Saved = Saved with { Address = there.Address };
            if (!_isRemoved) store.Save(Saved);
            return connection;
        }
    }

    private async void Use(PcConnection connection)
    {
        // Lists from an earlier connection can't be used any more.
        ForgetResults();
        Problem = null;
        _connection = connection;
        RaiseChanged();

        _ = FollowRepairAsync();

        await connection.Closed; // comes back on the thread that called this, so the screens can be updated
        _connection = null;
        Problem = $"We lost the connection. {HowToConnect}";
        RaiseChanged();
    }

    // Picks up a repair that was already running when we connected.
    private async Task FollowRepairAsync()
    {
        try
        {
            if ((await AskAsync<StateReply>(Jobs.State)).IsRepairing) await RepairAsync();
        }
        catch (PcException)
        {
            // Lost again already.
        }
    }

    private static string Explain(string reason) => reason switch
    {
        Refusals.WrongCode => "That code isn't right. Check the code on the other PC and type it again.",
        Refusals.NoCode => "The other PC isn't showing a code. On it, open Utility Suite, choose \"My PCs\", and click \"Show a code\".",
        Refusals.Paused => "Disconnected by someone at that PC. They can allow it again there.",
        Refusals.NotAdded => "That PC no longer lets this one look after it. Remove it from this list, then add it again.",
        Refusals.OtherVersion => "That PC has a different version of Utility Suite. Put the newest version on both.",
        _ => "That PC said no."
    };
}
