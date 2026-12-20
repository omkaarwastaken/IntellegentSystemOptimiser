using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Remote;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

// One PC in the list, with what it's doing or how it is.
public sealed class PcRow : INotifyPropertyChanged
{
    private bool _isTicked = true;

    public PcRow(Pc pc)
    {
        Pc = pc;
        pc.PropertyChanged += (_, _) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    public Pc Pc { get; }

    public string Name => Pc.Name;
    public string TickName => $"Include {Pc.Name}";
    public string RemoveName => $"Remove {Pc.Name} from the list";
    public bool IsThisPc => Pc.IsThisPc;
    public bool IsConnected => Pc is not RemotePc { IsConnected: false };
    public bool IsWorking => Pc is RemotePc { IsConnecting: true } || Pc.IsChecking || Pc.Activity != null || Pc.RepairStep != null;
    public bool NeedsALook => IsConnected && !IsWorking && Pc.LastMessage == null && Pc.WorthALook > 0;

    // Ready for something new to be started on it.
    public bool IsFree => IsConnected && !Pc.IsChecking && Pc.Activity == null;

    public bool IsTicked
    {
        get => _isTicked;
        set
        {
            _isTicked = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsTicked)));
        }
    }

    public string Status => Pc switch
    {
        RemotePc { IsConnecting: true } => "Connecting…",
        RemotePc { IsConnected: false } remote => remote.Problem ?? "Not connected",
        { Activity: { } activity } => activity,
        { IsChecking: true } => "Checking…",
        { RepairStep: { } step } => $"Repairing Windows. {step}",
        { LastMessage: { } message } => message,
        { IsUnchecked: true } => "Not checked yet",
        { WorthALook: > 0 } => $"{Words.Count(Pc.WorthALook, "thing")} worth a look",
        { IsFullyChecked: true } => "Looks good",
        _ => "So far, so good"
    };

    public event PropertyChangedEventHandler? PropertyChanged;
}

// Several PCs in one list, so they can all be looked after from here. Optional: nothing on this page happens, and nothing
// is sent to the network, until the user adds a PC or switches the helper on.
public partial class MyPcsPage : UserControl
{
    private readonly ObservableCollection<PcRow> _rows = [];
    private readonly MyPcs _pcs = MyPcs.Current;
    private bool _isStarting;

    public MyPcsPage()
    {
        InitializeComponent();

        Pcs.ItemsSource = _rows;
        AddRow(ThisPc.Current);
        foreach (var pc in _pcs.Others) AddRow(pc);
        UpdateButtons();

        Loaded += (_, _) =>
        {
            if (_pcs.Others.Count > 0) _pcs.KeepConnected();
            if (HelperSetup.IsOn) HelperSetup.StartHelper(); // in case it isn't running
            ShowHelper();
        };
    }

    private List<PcRow> Ready => _rows.Where(row => row is { IsTicked: true, IsFree: true }).ToList();

    private void AddRow(Pc pc)
    {
        var row = new PcRow(pc);
        row.PropertyChanged += (_, _) => UpdateButtons();
        _rows.Add(row);
    }

    private void UpdateButtons()
    {
        Intro.Text = _pcs.Others.Count == 0
            ? "Have more than one PC on the same network? Add the others here, then check and tidy them all from this one. This is optional."
            : "Click a PC to see everything you can do for it. You can start something on one and carry on with another.";
        CheckButton.IsEnabled = CleanButton.IsEnabled = !_isStarting && Ready.Count > 0;

        // The highlighted button is the one to start with.
        var isEmpty = _pcs.Others.Count == 0;
        AddButton.SetResourceReference(StyleProperty, isEmpty ? "AccentButtonStyle" : typeof(Button));
        CleanButton.SetResourceReference(StyleProperty, isEmpty ? typeof(Button) : "AccentButtonStyle");
    }

    private void Pc_Click(object sender, RoutedEventArgs e) => MainWindow.Current.OpenPc(RowOf(sender).Pc);

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        if (AddPcDialog.Show(_pcs) is not { } added) return;

        foreach (var old in _rows.Where(row => row.Pc is RemotePc pc && pc.Saved.Fingerprint == added.Saved.Fingerprint).ToList()) _rows.Remove(old);
        AddRow(added);
        UpdateButtons();
        _pcs.KeepConnected();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        var row = RowOf(sender);
        if (row.Pc is not RemotePc pc) return;
        if (!ConfirmDialog.Ask($"Remove {pc.Name} from this list?",
                "You won't be able to look after it from here any more. Nothing on that PC is changed, and you can add it again later.", "Remove"))
        {
            return;
        }

        _pcs.Remove(pc);
        _rows.Remove(row);
        UpdateButtons();
    }

    private async void Check_Click(object sender, RoutedEventArgs e) => await Task.WhenAll(Ready.Select(row => row.Pc.CheckAsync()));

    // Only leftover files. Which downloads or apps can go is different for every PC, so that's chosen on its own pages.
    private async void Clean_Click(object sender, RoutedEventArgs e)
    {
        _isStarting = true;
        UpdateButtons();

        List<Pc> pcs;
        try
        {
            var found = await Task.WhenAll(Ready.Select(row => LookForLeftoversAsync(row.Pc)));
            pcs = found.OfType<Pc>().ToList();
        }
        finally
        {
            _isStarting = false;
            UpdateButtons();
        }

        if (pcs.Count == 0)
        {
            ConfirmDialog.Tell("Nothing to clean up", "There are no leftover files on the ticked PCs that we could reach.");
            return;
        }

        var plan = pcs.Select(pc => $"•  {pc.Name}: {Words.Size(pc.Results.CleanUp!.LeftoverBytes)} in {Words.Count(pc.Results.CleanUp.LeftoverPaths.Count, "leftover item")}");
        if (!ConfirmDialog.Ask($"Free up space on {Words.Count(pcs.Count, "PC")}?",
                string.Join("\n", plan) + "\n\nThese are temporary files that nothing has touched for at least a week. They'll be deleted for good. Downloads aren't touched, and anything in use is left alone.",
                "Clean up"))
        {
            return;
        }

        await Task.WhenAll(pcs.Select(CleanAsync));
    }

    // Returns the PC if it has something to clean up.
    private static async Task<Pc?> LookForLeftoversAsync(Pc pc)
    {
        pc.LastMessage = null;
        pc.Activity = "Looking for leftover files…";
        try
        {
            pc.Results.CleanUp = await pc.ScanCleanUpAsync();
            if (pc.Results.CleanUp.LeftoverPaths.Count > 0) return pc;
            pc.LastMessage = "No leftover files to clean up";
        }
        catch (PcException ex)
        {
            pc.LastMessage = ex.Message;
        }
        finally
        {
            pc.Activity = null;
            pc.Refreshed(Area.CleanUp);
        }

        return null;
    }

    private static async Task CleanAsync(Pc pc)
    {
        if (pc.Activity != null || pc.Results.CleanUp is not { } scan) return; // something else was started on it meanwhile

        try
        {
            CleanUpResult result;
            using (MainWindow.Current.Changing(pc, "Cleaning up…")) result = await pc.CleanUpAsync(scan, leftovers: true, []);

            pc.LastMessage = $"Done! {Words.Size(result.BytesFreed)} freed."
                + (result.LeftAlone > 0 ? $" {Words.Count(result.LeftAlone, "item was", "items were")} in use or protected, so we left {(result.LeftAlone == 1 ? "it" : "them")} alone." : "");
            pc.Results.CleanUp = await pc.ScanCleanUpAsync();
            pc.Refreshed(Area.CleanUp);
        }
        catch (PcException ex)
        {
            pc.LastMessage = ex.Message;
        }
    }

    private void ShowHelper(string? problem = null)
    {
        var isOn = HelperSetup.IsOn;
        HelperSwitch.IsChecked = isOn;
        HelperButton.Visibility = isOn ? Visibility.Visible : Visibility.Collapsed;
        HelperButton.Content = isOn && HelperSetup.IsOutOfDate ? "Update" : "Show a code";
        HelperText.Text = problem ?? (
            !isOn ? "Off. Switch this on if you want to look after this PC from another one on the same network."
            : HelperSetup.IsOutOfDate ? "On, but still using another version. Click Update so it matches this one. Windows will ask for your permission."
            : "On. PCs you've added a code to can look after this one while you're signed in.");
    }

    private async void Helper_Click(object sender, RoutedEventArgs e)
    {
        // The switch shows where things really are, not where the user would like them to be.
        var turnOn = !HelperSetup.IsOn;
        HelperSwitch.IsChecked = !turnOn;

        if (turnOn && !ConfirmDialog.Ask("Let another PC look after this one?",
                "A PC you choose, on the same network, will be able to check this PC and do the jobs in Utility Suite, such as cleaning up files, closing or removing apps, and repairing Windows. " +
                "It will see the names of the files and apps those jobs are about.\n\n" +
                "Only do this if you own both PCs or trust the person at the other one. You'll see a message here whenever it's connected, and you can stop it at any time.\n\n" +
                "Windows will ask for your permission once. The helper then starts by itself when you sign in.",
                "Switch on"))
        {
            return;
        }

        if (turnOn)
        {
            await InstallHelperAsync("Setting it up…");
            return;
        }

        HelperSwitch.IsEnabled = HelperButton.IsEnabled = false;
        try
        {
            HelperText.Text = "Switching it off…";
            ShowHelper(await Task.Run(HelperSetup.SwitchOffAsync) == PermissionResult.Done
                ? null
                : "Off, and no other PC can connect. Some unused parts are still in Program Files, because Windows wasn't given permission to remove them. To remove them, switch this on and off again.");
        }
        finally
        {
            HelperSwitch.IsEnabled = HelperButton.IsEnabled = true;
        }
    }

    // Switches the helper on, or updates it.
    private async Task InstallHelperAsync(string progress)
    {
        HelperSwitch.IsEnabled = HelperButton.IsEnabled = false;
        HelperText.Text = progress;
        try
        {
            ShowHelper(await Task.Run(HelperSetup.SwitchOnAsync) switch
            {
                PermissionResult.Done => null,
                PermissionResult.Refused => "Nothing was changed, because Windows wasn't given permission.",
                _ => "That didn't work. Please try again." + (HelperSetup.LastProblem is { } detail ? $" If you ask someone for help, show them this: {detail.Split('\n')[0].Trim()}" : "")
            });
        }
        finally
        {
            HelperSwitch.IsEnabled = HelperButton.IsEnabled = true;
        }
    }

    private async void HelperButton_Click(object sender, RoutedEventArgs e)
    {
        if (HelperSetup.IsOutOfDate)
        {
            await InstallHelperAsync("Updating it…");
            return;
        }

        await Task.Run(() =>
        {
            HelperSetup.StartHelper();
            HelperSignals.ShowWindow();
        });
    }

    private static PcRow RowOf(object sender) => (PcRow)((FrameworkElement)sender).DataContext;
}
