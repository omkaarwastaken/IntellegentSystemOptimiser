using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Remote;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public sealed class HomeCard(string title, string icon, string about, Action open) : INotifyPropertyChanged
{
    public string Title { get; } = title;
    public string Icon { get; } = icon;
    public string About { get; } = about;
    public Action Open { get; } = open;

    public CardState State { get; private set; }
    public string Status { get; private set; } = about;

    public string Label => State switch
    {
        CardState.Checking => "Checking…",
        CardState.Good => "Good",
        CardState.LookAt => "Take a look",
        CardState.Optional => "Optional",
        CardState.Unknown => "Couldn't check",
        _ => ""
    };

    public void Show(CardState state, string status)
    {
        if (State == state && Status == status) return;
        (State, Status) = (state, status);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); // null = everything changed
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

// Everything that can be done for one PC: this one, or another one from My PCs.
public partial class HomePage : UserControl
{
    private readonly Pc _pc;
    private readonly Dictionary<Area, HomeCard> _areas;
    private readonly Dictionary<Area, ChoicePage> _pages = [];
    private readonly HomeCard _repair;
    private readonly HomeCard? _myPcs;

    public HomePage(Pc pc)
    {
        _pc = pc;
        InitializeComponent();

        _areas = new()
        {
            [Area.CleanUp] = new("Free up space", "\uEA99", "Remove files that apps have left behind",
                () => OpenList(Area.CleanUp, () => new CleanUpPage(pc))),
            [Area.StartUp] = new("Start up faster", "\uE7E8", "Choose which apps open when the PC is turned on",
                () => Open(Area.StartUp, new StartUpPage(pc))),
            [Area.BackgroundApps] = new("Unused apps", "\uE945", "Close apps that are running but not being used",
                () => OpenList(Area.BackgroundApps, () => new BackgroundAppsPage(pc))),
            [Area.ExtraApps] = new("Apps you may not need", "\uE71D", "Remove extras that came with Windows",
                () => OpenList(Area.ExtraApps, () => new ExtraAppsPage(pc))),
            [Area.Health] = new("PC health", "\uE95E", "Check the hard drive, recent crashes and updates",
                () => Open(Area.Health, new HealthPage(pc)))
        };
        _repair = new("Repair Windows", "\uE90F", "Only needed if Windows is acting strangely", Repair);

        var cards = _areas.Values.Append(_repair).ToList();
        if (pc.IsThisPc)
        {
            _myPcs = new("My PCs", "\uE977", "", () => MainWindow.Current.OpenMyPcs());
            cards.Add(_myPcs);
        }

        Cards.ItemsSource = cards;
        _pc.PropertyChanged += (_, _) => Refresh();
        Refresh();
    }

    // Called whenever something about the PC changes, and each time the user comes back here.
    public void Refresh()
    {
        foreach (var (area, card) in _areas)
        {
            var finding = _pc.Look(area);
            card.Show(finding?.State ?? CardState.NotChecked, string.IsNullOrEmpty(finding?.Status) ? card.About : finding.Status);
        }

        ShowRepair();

        var others = MyPcs.Current.Others.Count;
        _myPcs?.Show(CardState.NotChecked, others == 0
            ? "Look after your other PCs from this one, if you want to"
            : $"Look after {Words.Count(others, "other PC")} from this one");

        ShowHeadline();
    }

    private void Open(Area area, UserControl page) =>
        MainWindow.Current.Open(_pc.IsThisPc ? _areas[area].Title : $"{_areas[area].Title} · {_pc.Name}", page);

    // If the last one is still working, the user wants to see how it's getting on, not start again.
    private void OpenList(Area area, Func<ChoicePage> make)
    {
        if (!_pages.TryGetValue(area, out var page) || !page.IsWorking) _pages[area] = page = make();
        Open(area, page);
    }

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        if (_pc is RemotePc { IsConnected: false } remote) await remote.ConnectAsync();
        else await _pc.CheckAsync();
    }

    private void ShowHeadline()
    {
        var connected = _pc is not RemotePc { IsConnected: false };
        var connecting = _pc is RemotePc { IsConnecting: true };

        Cards.IsEnabled = connected;
        Cards.Opacity = connected ? 1 : 0.5;
        Progress.Visibility = _pc.IsChecking || connecting ? Visibility.Visible : Visibility.Collapsed;
        CheckButton.Visibility = _pc.IsChecking || connecting ? Visibility.Collapsed : Visibility.Visible;

        if (!connected)
        {
            Headline.Text = connecting ? $"Connecting to {_pc.Name}…" : $"{_pc.Name} isn't connected";
            SubHeadline.Text = connecting ? "This can take a moment." : ((RemotePc)_pc).Problem ?? "";
            CheckButton.Content = "Try again";
            return;
        }

        if (_pc.IsChecking)
        {
            Headline.Text = _pc.IsThisPc ? "Checking your PC…" : $"Checking {_pc.Name}…";
            SubHeadline.Text = "This takes about half a minute. We're only looking, not changing anything.";
            return;
        }

        if (_pc.IsUnchecked)
        {
            Headline.Text = _pc.IsThisPc ? "Let's check your PC" : $"Let's check {_pc.Name}";
            SubHeadline.Text = "We'll look for things that could make it run better, then let you decide what to do.";
            CheckButton.Content = _pc.IsThisPc ? "Check my PC" : "Check this PC";
            return;
        }

        CheckButton.Content = "Check again";

        if (_pc.WorthALook > 0)
        {
            Headline.Text = $"{Words.Count(_pc.WorthALook, "thing")} worth a look";
            SubHeadline.Text = "Click anything marked \"Take a look\" to see more. You decide what happens.";
        }
        else if (!_pc.IsFullyChecked)
        {
            Headline.Text = "So far, so good";
            SubHeadline.Text = "Check the whole PC to see the rest.";
        }
        else
        {
            Headline.Text = _pc.IsThisPc ? "Your PC looks good" : $"{_pc.Name} looks good";
            SubHeadline.Text = "There's nothing you need to do.";
        }
    }

    private void Card_Click(object sender, RoutedEventArgs e) => ((HomeCard)((FrameworkElement)sender).DataContext).Open();

    private void ShowRepair()
    {
        if (_pc.RepairStep is { } step) _repair.Show(CardState.Checking, step);
        else _repair.Show(CardState.NotChecked, _pc.LastRepair switch
        {
            null => _repair.About,
            PermissionResult.Done => _pc.IsThisPc ? "Finished" : "Finished. Restart that PC when it suits whoever uses it",
            PermissionResult.Refused => _pc.IsThisPc
                ? "Not started, because Windows wasn't given permission"
                : "Not started. On that PC, switch \"Let another PC look after this one\" off and on again",
            _ => "The repair didn't finish. You can try again"
        });
    }

    private async void Repair()
    {
        if (_pc.RepairStep != null) return; // already running

        if (!ConfirmDialog.Ask("Repair Windows?",
                "Windows will check its own files and replace any that are damaged. Documents, photos and apps aren't touched.\n\n" +
                (_pc.IsThisPc
                    ? "It can take up to half an hour, and you can keep using your PC. Windows will ask for your permission first."
                    : "It can take up to half an hour, and that PC can be used in the meantime. It must stay switched on, and plugged in if it's a laptop."),
                "Start repair", pc: _pc))
        {
            return;
        }

        await _pc.RepairAsync();
    }
}
