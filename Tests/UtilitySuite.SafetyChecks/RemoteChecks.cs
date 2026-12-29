using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text.Json;
using IntellegentSystemOptimiser.Startup.Models;
using IntellegentSystemOptimiser.Startup.Validation;
using UtilitySuite.Remote;
using UtilitySuite.Services;
using UtilitySuite.Shared.ProcessSafety;

// Looking after one PC from another: only a PC the user added can connect, and it can only do what the app itself offers.
// Both ends run here, and talk to each other inside this PC only.
public sealed class RemoteChecks(Action<string, bool> check, string lab)
{
    private static readonly string Local = IPAddress.Loopback.ToString();

    private readonly List<RemoteStore> _stores = [];

    public async Task RunAsync()
    {
        IdentityIsKeptOnce();
        try
        {
            await RunAllAsync();
        }
        finally
        {
            foreach (var store in _stores.Where(store => Directory.Exists(store.Folder))) store.Identity.Delete();
        }
    }

    private async Task RunAllAsync()
    {
        Func<Task>[] parts =
        [
            PairingAsync, WrongCodesAsync, CodeRunsOutAsync, SomeoneInTheMiddleAsync, FakeHelperAsync, StrangersAsync, DisconnectWhileWaitingAsync,
            EveryJobAsync, MadeUpRequestsAsync, NonsenseAsync, PauseAndRemoveAsync, LostConnectionAsync,
            NewAddressAsync, new NearbyChecks(check).RunAsync, RepairAsync, SeveralPcsAsync, RealPcAsync, AdministratorJobsAsync, HelperIsProtectedAsync, RealSetUpAsync
        ];

        // Codes take a lot of calculating, on purpose. With too many parts at once, a slow computer would run into time limits.
        using var turns = new SemaphoreSlim(Math.Clamp(Environment.ProcessorCount / 2, 1, 8));
        await Task.WhenAll(parts.Select(part => Task.Run(async () =>
        {
            await turns.WaitAsync();
            try { await part(); }
            catch (Exception ex) { check($"{part.Method.Name} ended early: {ex}", false); }
            finally { turns.Release(); }
        })));
    }

    private RemoteStore NewStore()
    {
        lock (_stores)
        {
            var store = new RemoteStore(Path.Combine(lab, "pcs", _stores.Count.ToString()));
            _stores.Add(store);
            return store;
        }
    }

    // Windows stores private keys as files. Opening one in the wrong way leaves another copy behind every time.
    private void IdentityIsKeptOnce()
    {
        var keys = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Crypto", "Keys");
        var before = Directory.Exists(keys) ? Directory.GetFiles(keys).Length : 0;

        var store = NewStore();
        var fingerprints = Enumerable.Range(0, 5).Select(_ => new RemoteStore(store.Folder).Identity.Fingerprint).Distinct().ToList();
        check("who this PC is stays the same", fingerprints.Count == 1);
        check("its private key is stored once", Directory.GetFiles(keys).Length == before + 1);

        var canCopy = true;
        try { store.Identity.Certificate.GetECDsaPrivateKey()!.ExportPkcs8PrivateKey(); }
        catch (System.Security.Cryptography.CryptographicException) { canCopy = false; }
        check("and can't be copied", !canCopy);

        File.WriteAllText(Path.Combine(store.Folder, "identity.json"), "damaged");
        var replacement = new RemoteStore(store.Folder).Identity;
        check("a damaged identity is replaced", replacement.Fingerprint != fingerprints[0]);
        replacement.Delete(); // the first one is deleted at the end, with all the others

        var shared = NewStore().Folder;
        var atOnce = new string[4];
        Parallel.For(0, 4, i => atOnce[i] = new RemoteStore(shared).Identity.Fingerprint);
        check("two programs that need it at once agree on it", atOnce.Distinct().Count() == 1);
    }

    private HelperHost Host(Pc pc, RemoteStore? store = null, TimeSpan? codeLifetime = null, int port = 0)
    {
        var host = new HelperHost(store ?? NewStore(), pc, IPAddress.Loopback, port)
        {
            CodeLifetime = codeLifetime ?? TimeSpan.FromMinutes(10)
        };
        host.Start();
        return host;
    }

    private static async Task<RemotePc> AddAsync(RemoteStore main, HelperHost host)
    {
        host.ShowCode();
        return await RemotePc.PairAsync(main, Local, host.Port, host.Code!);
    }

    private static async Task<string?> ProblemAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception ex)
        {
            return ex is RefusedException refused ? refused.Reason : $"{ex.GetType().Name}: {ex.Message}";
        }
    }

    private static async Task<bool> SoonAsync(Func<bool> condition, int seconds = 10)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            if (condition()) return true;
            await Task.Delay(20);
        }

        return condition();
    }

    private static string Other(string code) => (code[0] == 'A' ? 'B' : 'A') + code[1..];

    private async Task PairingAsync()
    {
        check("a code is read however it's typed", PairingCode.Read(" k7qf-3m9t ") == "K7QF3M9T" && PairingCode.Read("K7QF3M9") == null && PairingCode.Read("K7QF3M90") == null);

        var helper = NewStore();
        var main = NewStore();
        using var host = Host(new PretendPc(), helper);

        check("a PC can't be added while no code is showing", await ProblemAsync(() => PcConnection.PairAsync(main.Identity, Local, host.Port, "K7QF3M9T")) == Refusals.NoCode);

        host.ShowCode();
        var code = host.Code!;
        var pc = await RemotePc.PairAsync(main, Local, host.Port, code, "Dad's laptop");

        check("the right code adds the PC", pc is { IsConnected: true, Name: "Dad's laptop" } && main.Pcs.Count == 1 && helper.Allowed.Count == 1);
        check("a code works only once", host.Code == null && await ProblemAsync(() => PcConnection.PairAsync(NewStore().Identity, Local, host.Port, code)) == Refusals.NoCode);

        pc.Disconnect();
        check("the main PC notices when it's disconnected", await SoonAsync(() => !pc.IsConnected));
        check("a PC that was added can connect again without a code", await new RemotePc(main, main.Pcs[0]).ConnectAsync());
    }

    private async Task WrongCodesAsync()
    {
        var helper = NewStore();
        var stranger = NewStore().Identity;
        using var host = Host(new PretendPc(), helper);
        host.ShowCode();
        var code = host.Code!;

        // All at once, which mustn't get anyone extra tries.
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ProblemAsync(() => PcConnection.PairAsync(stranger, Local, host.Port, Other(code)))));
        check("a wrong code is refused", answers.All(answer => answer == Refusals.WrongCode) && helper.Allowed.Count == 0);
        check("after five wrong tries the code is replaced", host.Code != null && host.Code != code);
        check("so the old one no longer works", await ProblemAsync(() => PcConnection.PairAsync(stranger, Local, host.Port, code)) == Refusals.WrongCode);
    }

    private async Task CodeRunsOutAsync()
    {
        using var host = Host(new PretendPc(), codeLifetime: TimeSpan.FromSeconds(1));
        host.ShowCode();
        var code = host.Code!;
        await Task.Delay(1200);
        check("a code that has run out doesn't work", await ProblemAsync(() => PcConnection.PairAsync(NewStore().Identity, Local, host.Port, code)) is Refusals.WrongCode or Refusals.NoCode && host.Code != code);
    }

    // The user types the right code, but another computer has placed itself between the two PCs and passes everything on.
    private async Task SomeoneInTheMiddleAsync()
    {
        var helper = NewStore();
        var main = NewStore();
        var middle = NewStore().Identity;
        using var host = Host(new PretendPc(), helper);
        host.ShowCode();

        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var relay = Task.Run(async () =>
        {
            using var fromMain = await listener.AcceptTcpClientAsync();
            using var toHelper = new TcpClient();
            await toHelper.ConnectAsync(IPAddress.Loopback, host.Port);
            var (mainSide, _) = await SecureLink.AsHelperAsync(fromMain.GetStream(), middle, default);
            var (helperSide, _) = await SecureLink.AsMainAsync(toHelper.GetStream(), middle, default);
            await Task.WhenAny(mainSide.CopyToAsync(helperSide), helperSide.CopyToAsync(mainSide));
            await Task.Delay(200);
        });

        var problem = await ProblemAsync(() => PcConnection.PairAsync(main.Identity, Local, ((IPEndPoint)listener.LocalEndpoint).Port, host.Code!));
        check("a computer in the middle can't join in, even when the code is right", problem == Refusals.WrongCode && helper.Allowed.Count == 0);
        await relay;
        listener.Stop();
    }

    // Something that says "welcome" without knowing the code.
    private async Task FakeHelperAsync()
    {
        var fake = NewStore().Identity;
        var main = NewStore();
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var serving = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            var (secure, _) = await SecureLink.AsHelperAsync(client.GetStream(), fake, default);
            using var messages = new MessageStream(secure);
            await messages.ReceiveAsync(4096);
            await messages.SendAsync(Message.With(0, nameof(Prove), new Prove(new byte[16])));
            await messages.ReceiveAsync(4096);
            await messages.SendAsync(Message.With(0, nameof(Welcome), new Welcome("Dad's laptop", new byte[32])));
            await Task.Delay(200);
        });

        var problem = await ProblemAsync(() => RemotePc.PairAsync(main, Local, ((IPEndPoint)listener.LocalEndpoint).Port, "K7QF3M9T"));
        check("a PC that doesn't know the code can't pretend to be the right one", problem?.Contains("code isn't right") == true && main.Pcs.Count == 0);
        await serving;
        listener.Stop();
    }

    private async Task StrangersAsync()
    {
        var helper = NewStore();
        var main = NewStore();
        var done = new PretendPc();
        using var host = Host(done, helper);
        await AddAsync(main, host);

        var mine = helper.Identity.Fingerprint;
        check("a PC that was never added is refused", await ProblemAsync(() => PcConnection.OpenAsync(NewStore().Identity, Local, host.Port, mine)) == Refusals.NotAdded);
        check("an address that now belongs to another PC is refused",
            (await ProblemAsync(() => PcConnection.OpenAsync(main.Identity, Local, host.Port, NewStore().Identity.Fingerprint)))?.StartsWith(nameof(WrongPcException)) == true);
        check("names from other PCs are made safe to show", RemoteStore.CleanName("Evil\r\n\u202EPC" + new string('x', 99)) is { Length: 40 } name && name.StartsWith("EvilPC") && RemoteStore.CleanName(" ") == "Unnamed PC");
    }

    private async Task EveryJobAsync()
    {
        var there = new PretendPc();
        using var host = Host(there);
        var pc = await AddAsync(NewStore(), host);

        await pc.CheckAsync();
        check("everything on the other PC can be checked", pc is { IsFullyChecked: true, WorthALook: 4 } && pc.Results.CleanUp!.LeftoverPaths.Count == 1200);

        var file = pc.Results.CleanUp!.PersonalFiles[1];
        var cleaned = await pc.CleanUpAsync(pc.Results.CleanUp, leftovers: true, [file]);
        check("the results of a clean-up come back", cleaned is { Deleted: 1197, LeftAlone: 3, Recycled: 1 });

        var startUp = pc.Results.StartUp!.Apps[2];
        check("a start-up app can be switched off", await pc.SetStartUpAsync(startUp, on: false) == PermissionResult.Done && !(await pc.ScanStartUpAsync()).Apps[2].IsOn);

        var apps = pc.Results.BackgroundApps!;
        var running = await pc.CloseAppsAsync(apps, force: false);
        check("an app that doesn't close is reported", running.Count == 1 && ReferenceEquals(running[0], apps[1]));
        check("and can then be stopped", (await pc.CloseAppsAsync(running, force: true)).Count == 0);
        check("an app can be removed", (await pc.RemoveAppsAsync([pc.Results.ExtraApps![1]])).Count == 0);
        check("device updates can be checked", (await pc.CheckDeviceUpdatesAsync()).Result.Level == HealthLevel.Good);

        check("exactly what was asked for was done, and nothing else", there.Done.SequenceEqual(
        [
            @"clean leftovers C:\Users\Pretend\Downloads\setup.exe", "start-up Start-up app 3 False",
            "close Chat,Stubborn False", "close Stubborn True", "remove Weather"
        ]));
    }

    private async Task MadeUpRequestsAsync()
    {
        var there = new PretendPc();
        var helper = NewStore();
        var main = NewStore();
        using var host = Host(there, helper);
        await AddAsync(main, host);
        using var connection = await PcConnection.OpenAsync(main.Identity, Local, host.Port, helper.Identity.Fingerprint);

        async Task<string> Ask(string job, object? data = null) => (await connection.AskAsync(job, data)).Kind;

        check("nothing can be changed before a list was asked for", await Ask(Jobs.CloseApps, new CloseAppsRequest(["x:0"], true)) == Answers.Changed);

        var first = (await connection.AskAsync(Jobs.ScanCleanUp)).Read<CleanUpScan>();
        foreach (var file in new[] { @"C:\Windows\explorer.exe", first.PersonalFiles[0].FilePath, first.LeftoverPaths[0], $"{first.Key}:99", $"{first.Key}:-1", "", null! })
        {
            check($"a file can't be pointed at by name or guesswork: '{file}'", await Ask(Jobs.CleanUp, new CleanUpRequest(first.Key, true, [file])) == Answers.Changed);
        }

        var apps = (await connection.AskAsync(Jobs.ScanBackgroundApps)).Read<List<BackgroundApp>>();
        check("an app can't be passed off as a file", await Ask(Jobs.CleanUp, new CleanUpRequest(first.Key, false, [apps[0].Key])) == Answers.Changed);

        var second = (await connection.AskAsync(Jobs.ScanCleanUp)).Read<CleanUpScan>();
        check("a list that's out of date can't be used", await Ask(Jobs.CleanUp, new CleanUpRequest(first.Key, true, [])) == Answers.Changed
            && await Ask(Jobs.CleanUp, new CleanUpRequest(second.Key, true, [first.PersonalFiles[0].Key])) == Answers.Changed);

        using (var again = await PcConnection.OpenAsync(main.Identity, Local, host.Port, helper.Identity.Fingerprint))
        {
            check("nor can one from another connection", (await again.AskAsync(Jobs.CleanUp, new CleanUpRequest(second.Key, true, []))).Kind == Answers.Changed);
        }

        check("there's no job for running a command", await Ask("run", "cmd.exe") == Answers.Failed);
        check("a request that makes no sense fails", await Ask(Jobs.CleanUp) == Answers.Failed && await Ask(Jobs.CloseApps, 5) == Answers.Failed);
        check("after all that, nothing was changed", there.Done.Count == 0);
        check("and proper requests still work", await Ask(Jobs.CleanUp, new CleanUpRequest(second.Key, true, [])) == Answers.Done);
    }

    private async Task NonsenseAsync()
    {
        var helper = NewStore();
        var main = NewStore();
        using var host = Host(new PretendPc(), helper);
        var pc = await AddAsync(main, host);
        host.Patience = TimeSpan.FromSeconds(1);

        // Says nothing, or something that isn't ours.
        foreach (var bytes in new[] { Array.Empty<byte>(), "GET / HTTP/1.1\r\n\r\n"u8.ToArray(), new byte[5000] })
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, host.Port);
            if (bytes.Length > 0) await client.GetStream().WriteAsync(bytes);
            check($"a connection that sends {bytes.Length} bytes of nonsense is dropped", await IsClosedAsync(client));
        }

        host.Patience = TimeSpan.FromSeconds(20); // it must be refused for what it says, not for being slow

        // Encrypted properly, but claims that a huge message is on its way.
        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, host.Port);
            var (secure, _) = await SecureLink.AsMainAsync(client.GetStream(), NewStore().Identity, default);
            await secure.WriteAsync(new byte[] { 0xFF, 0xFF, 0xFF, 0x7F });
            check("a message that claims to be huge is refused", await IsClosedAsync(client));
        }

        // Many at once.
        host.Patience = TimeSpan.FromSeconds(1);
        var crowd = new List<TcpClient>();
        for (var i = 0; i < 40; i++)
        {
            var client = new TcpClient();
            crowd.Add(client);
            await client.ConnectAsync(IPAddress.Loopback, host.Port);
        }

        check("a crowd doesn't disturb a PC that's connected", (await pc.CheckHealthAsync()).Count == 2);
        await Task.Delay(1500);
        host.Patience = TimeSpan.FromSeconds(20);
        check("and others can connect again afterwards", await new RemotePc(main, main.Pcs[0]).ConnectAsync());
        crowd.ForEach(client => client.Dispose());

        static async Task<bool> IsClosedAsync(TcpClient client)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try
            {
                var buffer = new byte[4096];
                while (await client.GetStream().ReadAsync(buffer, limit.Token) > 0) { }
                return true;
            }
            catch (IOException)
            {
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }
    }

    private async Task PauseAndRemoveAsync()
    {
        var helper = NewStore();
        var main = NewStore();
        using var host = Host(new PretendPc(), helper);
        var pc = await AddAsync(main, host);

        check("the person at the PC can see who's connected", await SoonAsync(() => host.ConnectedMainPcs.Count == 1));
        host.Pause();
        check("they can disconnect it", await SoonAsync(() => !pc.IsConnected && host.ConnectedMainPcs.Count == 0));
        check("and it stays disconnected", !await pc.ConnectAsync() && pc.Problem?.Contains("Disconnected by someone") == true);
        host.Resume();
        check("until they allow it again", await pc.ConnectAsync());

        host.Forget(helper.Allowed[0]);
        check("a main PC that's removed is disconnected", await SoonAsync(() => !pc.IsConnected));
        check("and can't come back", !await pc.ConnectAsync() && pc.Problem?.Contains("no longer lets") == true);

        pc.Remove();
        check("a PC can be taken off the list", main.Pcs.Count == 0 && !await pc.ConnectAsync());
    }

    private async Task DisconnectWhileWaitingAsync()
    {
        var there = new PretendPc { Delay = TimeSpan.FromSeconds(2) };
        using var host = Host(there);
        var pc = await AddAsync(NewStore(), host);
        var files = await pc.ScanCleanUpAsync();
        var apps = await pc.ScanStartUpAsync();

        var cleaning = ProblemAsync(() => pc.CleanUpAsync(files, leftovers: true, []));
        await SoonAsync(() => host.Activity != null);
        var waiting = ProblemAsync(() => pc.SetStartUpAsync(apps.Apps[0], false));
        await Task.Delay(300); // it has arrived, and waits for the clean-up
        host.Pause();

        await Task.WhenAll(cleaning, waiting);
        check("what was under way when someone disconnects is finished", await SoonAsync(() => there.Done.Count > 0 && host.Activity == null) && there.Done[0].StartsWith("clean"));
        await Task.Delay(300);
        check("but nothing new is started", there.Done.Count == 1);
    }

    private async Task LostConnectionAsync()
    {
        var there = new PretendPc { Delay = TimeSpan.FromSeconds(0.5) };
        using var host = Host(there);
        var pc = await AddAsync(NewStore(), host);
        var scan = await pc.ScanCleanUpAsync();

        var cleaning = ProblemAsync(() => pc.CleanUpAsync(scan, leftovers: true, []));
        check("the person at the PC can see what's happening", await SoonAsync(() => host.Activity == "Cleaning up files"));
        pc.Disconnect();

        check("the main PC says the connection was lost", (await cleaning)?.Contains("lost the connection") == true);
        check("but a clean-up that had started is finished", await SoonAsync(() => there.Done.Count == 1 && host.Activity == null));
        check("it can connect again", await SoonAsync(() => !pc.IsConnected) && await pc.ConnectAsync());
        check("and the old list can't be used twice", (await ProblemAsync(() => pc.CleanUpAsync(scan, leftovers: true, [])))?.Contains("out of date") == true && there.Done.Count == 1);
        check("asking a PC that isn't connected gives a clear answer",
            (await ProblemAsync(() => new RemotePc(NewStore(), new SavedPc("Den", Local, 1, "x")).CheckHealthAsync()))?.Contains("Den isn't connected") == true);
    }

    // The router gave the other PC a new address, so it's no longer where it was.
    private async Task NewAddressAsync()
    {
        var helper = NewStore();
        var main = NewStore();
        using var host = Host(new PretendPc(), helper);
        await AddAsync(main, host);

        var found = await Discovery.FindAsync(host.Port, TimeSpan.FromSeconds(3));
        check("a PC can be found on the network", found.Any(pc => pc.Fingerprint == helper.Identity.Fingerprint && pc.Address == Local));

        // 127.0.0.2 is this PC too, but nothing answers there.
        var saved = main.Pcs[0] with { Address = "127.0.0.2" };
        main.Save(saved);
        check("a PC that moved is found again", await new RemotePc(main, saved).ConnectAsync() && main.Pcs[0].Address == Local);
    }

    private async Task RepairAsync()
    {
        var there = new PretendPc { HoldRepair = new TaskCompletionSource() };
        using var host = Host(there);
        var main = NewStore();
        var pc = await AddAsync(main, host);

        var repair = pc.RepairAsync();
        check("a repair shows how far it is", await SoonAsync(() => pc.RepairStep?.StartsWith("Step 2") == true));
        pc.Disconnect();
        await repair;
        check("losing the connection is reported", pc.LastRepair == PermissionResult.Failed && await SoonAsync(() => !pc.IsConnected));

        check("after connecting again, the repair is still there", await pc.ConnectAsync() && await SoonAsync(() => pc.RepairStep?.StartsWith("Step 2") == true));
        there.HoldRepair.SetResult();
        check("and its result comes through", await SoonAsync(() => pc is { RepairStep: null, LastRepair: PermissionResult.Done }));
        check("only one repair was started", there.Done.Count(done => done == "repair") == 1);
    }

    private async Task SeveralPcsAsync()
    {
        var main = NewStore();
        var theirs = Enumerable.Range(0, 3).Select(_ => new PretendPc { Delay = TimeSpan.FromSeconds(1) }).ToList();
        var hosts = theirs.Select(pc => Host(pc)).ToList();
        var pcs = new List<RemotePc>();
        foreach (var host in hosts) pcs.Add(await AddAsync(main, host));
        var scans = await Task.WhenAll(pcs.Select(pc => pc.ScanCleanUpAsync()));

        var atOnce = 0;
        var most = 0;
        await Task.WhenAll(pcs.Select(async (pc, i) =>
        {
            lock (pcs) most = Math.Max(most, ++atOnce);
            await pc.CleanUpAsync(scans[i], leftovers: true, i == 1 ? [scans[i].PersonalFiles[0]] : []);
            lock (pcs) atOnce--;
        }));

        check("several PCs are cleaned up at the same time", most == 3);
        check("and each one does only its own job", theirs.All(pc => pc.Done.Count == 1) && theirs[1].Done[0].EndsWith("holiday (1).zip") && theirs[0].Done[0] == "clean leftovers ");
        check("one PC's list means nothing to another", (await ProblemAsync(() => pcs[0].CleanUpAsync(scans[1], leftovers: true, [])))?.Contains("out of date") == true);
        check("all of them are remembered", main.Pcs.Count == 3);
        hosts.ForEach(host => host.Dispose());
    }

    // This real PC, looked at through a connection. Only looks.
    private async Task RealPcAsync()
    {
        using var host = Host(new HelperPc());
        var pc = await AddAsync(NewStore(), host);

        var startUp = await pc.ScanStartUpAsync();
        var here = StartUpService.Scan();
        check("the real list of start-up apps comes through", startUp.Apps.Select(app => (app.Name, app.IsOn)).SequenceEqual(here.Apps.Select(app => (app.Name, app.IsOn))));
        check("without saying that Windows will ask for permission", startUp.Apps.All(app => !app.Description.Contains("permission")));
        check("nothing but names is sent", !JsonSerializer.Serialize(startUp).Contains("Registry"));
        check("the real health check comes through", (await pc.CheckHealthAsync()).Any(item => item.Title == "Storage space"));
    }

    // The jobs that run with Windows' permission, asked for by any program this user runs.
    private async Task AdministratorJobsAsync()
    {
        using var me = WindowsIdentity.GetCurrent();
        var name = $"UtilitySuite.SafetyChecks.{Guid.NewGuid():N}";
        var changes = new List<string>();
        var work = new AdministratorJobs.Work(
            step => { step.Report("Step 1"); return Task.FromResult(true); },
            arguments => { lock (changes) changes.Add(string.Join(" ", arguments)); return StartUpService.ApplyAsAdministrator(arguments); });
        var serving = AdministratorJobs.ServeAsync(me.User!, name, work, TimeSpan.FromSeconds(5));

        Task<PermissionResult> Ask(string job, params string[] arguments) => AdministratorJobs.AskAsync(name, job, arguments, null, TimeSpan.FromSeconds(5));

        var steps = new List<string>();
        var progress = new Told(steps);
        check("a repair can be asked for", await AdministratorJobs.AskAsync(name, AdministratorJobs.Repair, null, progress, TimeSpan.FromSeconds(5)) == PermissionResult.Done && steps.Contains("Step 1"));
        check("any other job is refused", await Ask("run", "cmd.exe") == PermissionResult.Failed && changes.Count == 0);

        var notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");
        foreach (var arguments in new[]
        {
            new[] { StartUpService.AdministratorCommand, "off", "RunKey", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "SecurityHealth" },
            [StartUpService.AdministratorCommand, "off", "RunKey", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies", notepad],
            [StartUpService.AdministratorCommand, "off", "Service", "", "Dnscache"],
            [notepad],
            []
        })
        {
            check($"only an ordinary start-up app can be switched: '{string.Join(" ", arguments)}'", await Ask(AdministratorJobs.SetStartUp, arguments) == PermissionResult.Failed);
        }

        var taken = false;
        try { await AdministratorJobs.ServeAsync(me.User!, name, work, TimeSpan.FromSeconds(1)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { taken = true; }
        check("it won't share its name with another program that's listening", taken);

        check("it closes when there's nothing to do", await Task.WhenAny(serving, Task.Delay(20_000)) == serving);
    }

    private sealed class Told(List<string> steps) : IProgress<string>
    {
        public void Report(string step) => steps.Add(step);
    }

    private Task HelperIsProtectedAsync()
    {
        var helper = Path.Combine(HelperSetup.InstallFolder, "UtilitySuite.exe");
        check("the helper is never offered in Unused apps", ProtectedSoftware.ClassifyRunning(helper) != ProtectionReason.None);
        check("nor in Start up faster", new StartupSafetyValidator().Validate(new StartupCandidate
        {
            Source = StartupSource.RunKey, RegistryHive = "HKCU", RegistryKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", Identifier = "x", ProgramPath = helper
        }) != StartupSafetyDecision.Approved);

        var files = HelperSetup.FilesToInstall().Select(Path.GetFileName).ToList();
        check("the helper is installed with everything it needs", files.Contains("UtilitySuite.exe") && files.Contains("UtilitySuite.dll"));

        // Windows reads the task and says whether it's well-formed, without adding it.
        const int OnlyValidate = 1, AsService = 5;
        using var me = WindowsIdentity.GetCurrent();
        string? problem = null;
        try
        {
            dynamic tasks = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
            tasks.Connect();
            tasks.GetFolder(@"\").RegisterTask("UtilitySuite.SafetyChecks", HelperSetup.TaskXml(me.User!, @"C:\A & B\UtilitySuite.exe"), OnlyValidate, "SYSTEM", null, AsService, HelperSetup.TaskAccess(me.User!));
        }
        catch (Exception ex)
        {
            problem = ex.Message;
        }

        check($"Windows understands the helper's task ({problem})", problem == null);
        return Task.CompletedTask;
    }

    // Needs administrator rights, which GitHub's computers have. Skipped if the helper is really in use on this PC.
    private async Task RealSetUpAsync()
    {
        if (!Elevation.IsAdministrator || AdministratorJobs.IsSetUp || Directory.Exists(HelperSetup.InstallFolder))
        {
            Console.WriteLine("Skipped: switching the helper on and off for real needs administrator rights, and a PC where it's off.");
            return;
        }

        using var me = WindowsIdentity.GetCurrent();
        var isSetUp = HelperSetup.ApplyAsAdministrator([HelperSetup.AdministratorCommand, "on", me.User!.Value]);
        check($"the helper can be set up ({HelperSetup.LastProblem})", isSetUp);
        check("its task is there", AdministratorJobs.IsSetUp);

        // Reaches the real task, which runs as Windows itself, and is turned down there.
        var answer = await AdministratorJobs.RunAsync(AdministratorJobs.SetStartUp, ["nothing"]);
        check($"its task answers ({answer})", answer == PermissionResult.Failed);

        var isGone = HelperSetup.ApplyAsAdministrator([HelperSetup.AdministratorCommand, "off", me.User!.Value]);
        check($"the helper can be taken away ({HelperSetup.LastProblem})", isGone);
        check("and nothing is left behind", !AdministratorJobs.IsSetUp && !Directory.Exists(HelperSetup.InstallFolder));
    }
}
