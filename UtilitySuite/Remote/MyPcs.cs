using System.Collections.ObjectModel;

namespace UtilitySuite.Remote;

// The other PCs that this one looks after. Does nothing at all, on this PC or the network, until the user has added one
// and opens My PCs.
public sealed class MyPcs
{
    private static readonly TimeSpan TryAgainAfter = TimeSpan.FromSeconds(10);

    private readonly RemoteStore _store;
    private bool _isStarted;

    public MyPcs(RemoteStore store)
    {
        _store = store;
        Others = new ObservableCollection<RemotePc>(store.Pcs.Select(saved => new RemotePc(store, saved)));
    }

    public static MyPcs Current { get; } = new(RemoteStore.ForThisUser);

    public ObservableCollection<RemotePc> Others { get; }

    // Keeps trying to connect to the PCs that aren't connected, for as long as the app is open.
    public async void KeepConnected()
    {
        if (_isStarted) return;
        _isStarted = true;

        while (true)
        {
            foreach (var pc in Others.Where(pc => !pc.IsConnected).ToList()) _ = pc.ConnectAsync();
            await Task.Delay(TryAgainAfter);
        }
    }

    // Throws a PcException that says what to do if it doesn't work.
    public async Task<RemotePc> AddAsync(string address, string code, string? name)
    {
        var added = await RemotePc.PairAsync(_store, address, RemoteStore.DefaultPort, code, name);

        // Adding a PC again, for example after it was reset, takes the place of the old one.
        if (Others.FirstOrDefault(pc => pc.Saved.Fingerprint == added.Saved.Fingerprint) is { } old)
        {
            old.Disconnect();
            Others.Remove(old);
        }

        Others.Add(added);
        return added;
    }

    public void Remove(RemotePc pc)
    {
        pc.Remove();
        Others.Remove(pc);
    }
}
