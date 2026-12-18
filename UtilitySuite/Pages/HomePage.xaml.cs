using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public enum CardState
{
    NotChecked,
    Checking,
    Good,
    LookAt,
    Optional,
    Unknown
}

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
        (State, Status) = (state, status);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); // null = everything changed
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class HomePage : UserControl
{
    private const long WorthCleaningBytes = 100L * 1024 * 1024;
    private const int ManyStartUpApps = 4;
    private const long WorthClosingBytes = 500L * 1024 * 1024;

    private readonly HomeCard _cleanUp, _startUp, _background, _extraApps, _health, _repair;
    private readonly HomeCard[] _checked;
    private bool _isChecking;

    public HomePage()
    {
        InitializeComponent();

        _cleanUp = new("Free up space", "\uEA99", "Remove files that apps have left behind",
            () => MainWindow.Current.Open("Free up space", new CleanUpPage()));
        _startUp = new("Start up faster", "\uE7E8", "Choose which apps open when you turn on your PC",
            () => MainWindow.Current.Open("Start up faster", new StartUpPage()));
        _background = new("Unused apps", "\uE945", "Close apps that are running but not being used",
            () => MainWindow.Current.Open("Unused apps", new BackgroundAppsPage()));
        _extraApps = new("Apps you may not need", "\uE71D", "Remove extras that came with Windows",
            () => MainWindow.Current.Open("Apps you may not need", new ExtraAppsPage()));
        _health = new("PC health", "\uE95E", "Check your hard drive, recent crashes and updates",
            () => MainWindow.Current.Open("PC health", new HealthPage()));
        _repair = new("Repair Windows", "\uE90F", "Only needed if Windows is acting strangely", Repair);

        _checked = [_cleanUp, _startUp, _background, _extraApps, _health];
        Cards.ItemsSource = new[] { _cleanUp, _startUp, _background, _extraApps, _health, _repair };
    }

    // Called each time the user comes back here, so it always reflects what they just did.
    public void Refresh()
    {
        if (_isChecking) return;

        if (PcCheck.CleanUp is { } cleanUp) ShowCleanUp(cleanUp);
        if (PcCheck.StartUp is { } startUp) ShowStartUp(startUp);
        if (PcCheck.BackgroundApps is { } background) ShowBackground(background);
        if (PcCheck.ExtraApps is { } extraApps) ShowExtraApps(extraApps);
        if (PcCheck.Health is { } health) ShowHealth(health);

        ShowHeadline();
    }

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        _isChecking = true;
        CheckButton.Visibility = Visibility.Collapsed;
        Progress.Visibility = Visibility.Visible;
        Headline.Text = "Checking your PC…";
        SubHeadline.Text = "This takes about half a minute. We're only looking, not changing anything.";

        foreach (var card in _checked) card.Show(CardState.Checking, card.About);

        await Task.WhenAll(
            CheckAsync(_cleanUp, CleanUpService.Scan, result => ShowCleanUp(PcCheck.CleanUp = result)),
            CheckAsync(_startUp, StartUpService.Scan, result => ShowStartUp(PcCheck.StartUp = result)),
            CheckAsync(_background, BackgroundAppsService.Scan, result => ShowBackground(PcCheck.BackgroundApps = result)),
            CheckAsync(_extraApps, ExtraAppsService.Scan, result => ShowExtraApps(PcCheck.ExtraApps = result)),
            CheckAsync(_health, HealthService.Check, result => ShowHealth(PcCheck.Health = result)));

        _isChecking = false;
        Progress.Visibility = Visibility.Collapsed;
        CheckButton.Visibility = Visibility.Visible;
        ShowHeadline();
    }

    private static async Task CheckAsync<T>(HomeCard card, Func<T> check, Action<T> show)
    {
        try
        {
            show(await Task.Run(check));
        }
        catch
        {
            card.Show(CardState.Unknown, "Something got in the way. Click to try again.");
        }
    }

    private void ShowHeadline()
    {
        if (_checked.All(card => card.State == CardState.NotChecked))
        {
            Headline.Text = "Let's check your PC";
            SubHeadline.Text = "We'll look for things that could make it run better, then let you decide what to do.";
            CheckButton.Content = "Check my PC";
            return;
        }

        CheckButton.Content = "Check again";

        var toLookAt = _checked.Count(card => card.State == CardState.LookAt);
        if (toLookAt > 0)
        {
            Headline.Text = $"{Words.Count(toLookAt, "thing")} worth a look";
            SubHeadline.Text = "Click anything marked \"Take a look\" to see more. You decide what happens.";
        }
        else if (_checked.Any(card => card.State is CardState.NotChecked or CardState.Unknown))
        {
            Headline.Text = "So far, so good";
            SubHeadline.Text = "Check your whole PC to see the rest.";
        }
        else
        {
            Headline.Text = "Your PC looks good";
            SubHeadline.Text = "There's nothing you need to do.";
        }
    }

    private void ShowCleanUp(CleanUpScan scan)
    {
        if (scan.LeftoverBytes >= WorthCleaningBytes)
        {
            _cleanUp.Show(CardState.LookAt, $"{Words.Size(scan.LeftoverBytes)} of leftover files can be removed");
        }
        else if (scan.PersonalFiles.Count > 0)
        {
            _cleanUp.Show(CardState.Optional, $"{Words.Count(scan.PersonalFiles.Count, "item")} in your Downloads you may not need");
        }
        else
        {
            _cleanUp.Show(CardState.Good, "Your PC is already tidy");
        }
    }

    private void ShowStartUp(StartUpScan scan) => _startUp.Show(
        scan.OnCount >= ManyStartUpApps ? CardState.LookAt : CardState.Good,
        scan.OnCount == 0
            ? "No extra apps open when you turn on your PC"
            : $"{Words.Count(scan.OnCount, "app opens", "apps open")} when you turn on your PC");

    private void ShowBackground(List<BackgroundApp> apps) => _background.Show(
        // A few quiet apps in the background are normal, so only suggest closing them when it would really help.
        apps.Count == 0 ? CardState.Good
            : apps.Sum(app => app.Parts.Sum(part => part.WorkingSetBytes)) >= WorthClosingBytes ? CardState.LookAt
            : CardState.Optional,
        apps.Count > 0
            ? $"{Words.Count(apps.Count, "app is", "apps are")} running but not being used"
            : "No unused apps are running");

    private void ShowExtraApps(List<ExtraApp> apps) => _extraApps.Show(
        apps.Count > 0 ? CardState.Optional : CardState.Good,
        apps.Count > 0
            ? $"{Words.Count(apps.Count, "app")} that came with Windows, if you want to remove any"
            : "No unneeded extras found");

    private void ShowHealth(List<HealthItem> items)
    {
        if (items.FirstOrDefault(item => item.Level == HealthLevel.LookAt) is { } problem)
        {
            _health.Show(CardState.LookAt, $"{problem.Title}: click to see more");
        }
        else if (items.Any(item => item.Level == HealthLevel.Unknown))
        {
            _health.Show(CardState.Unknown, "Some things couldn't be checked");
        }
        else
        {
            _health.Show(CardState.Good, "No problems found");
        }
    }

    private void Card_Click(object sender, RoutedEventArgs e) => ((HomeCard)((FrameworkElement)sender).DataContext).Open();

    private async void Repair()
    {
        if (_repair.State == CardState.Checking) return; // already running in its own window

        if (!ConfirmDialog.Ask("Repair Windows?",
                "Windows will check its own files and replace any that are damaged. Your documents, photos and apps aren't touched.\n\n" +
                "It can take up to half an hour, and you can keep using your PC. Windows will ask for your permission first.",
                "Start repair"))
        {
            return;
        }

        _repair.Show(CardState.Checking, "Running in its own window");
        var result = await Elevation.RunAsync(RepairWindow.AdministratorCommand);
        _repair.Show(CardState.NotChecked, result switch
        {
            PermissionResult.Done => "Finished",
            PermissionResult.Refused => "Not started, because Windows wasn't given permission",
            _ => "The repair didn't finish. You can try again"
        });
    }
}
