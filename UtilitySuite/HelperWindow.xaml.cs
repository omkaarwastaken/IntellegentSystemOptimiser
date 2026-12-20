using System.ComponentModel;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Threading;
using UtilitySuite.Remote;
using UtilitySuite.Services;

namespace UtilitySuite;

// The helper on a PC that's being looked after. It stays out of sight until another PC connects. Then it says so in a
// corner of the screen, so whoever is sitting here always knows, and can stop it.
public partial class HelperWindow : Window
{
    private readonly RemoteStore _store;
    private readonly HelperHost _host;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _isConnected;
    private bool _isStopping;

    public HelperWindow(RemoteStore store, HelperHost host)
    {
        InitializeComponent();
        WindowStartupLocation = WindowStartupLocation.Manual;

        _store = store;
        _host = host;
        _host.Changed += () => Dispatcher.BeginInvoke(Update);
        _clock.Tick += (_, _) => Update(); // a code that runs out replaces itself
    }

    public void Start()
    {
        try
        {
            _host.Start();
            Update();
        }
        catch (SocketException)
        {
            ConfirmDialog.Tell("This PC can't be looked after right now",
                "Someone else is signed in on this PC and their account is already being looked after, or another program is in the way. Restart the PC and sign in to your own account first.");
            Stop();
        }
    }

    // Just switched on, or the user clicked "Show a code" in My PCs.
    public void ShowForSetUp()
    {
        if (!_host.IsPaused && _host.Code == null) _host.ShowCode();
        Update();
        WindowState = WindowState.Normal;
        ShowActivated = true;
        Show();
        Activate();
    }

    private void Update()
    {
        if (_isStopping) return;

        var mainPcs = _host.ConnectedMainPcs;
        var allowed = _store.Allowed;
        var code = _host.Code;

        if (_host.IsPaused)
        {
            Headline.Text = "Disconnected";
            Message.Text = "No other PC can connect to this one until you allow it again, or restart this PC.";
            MainButton.Content = "Allow again";
        }
        else if (mainPcs.Count > 0)
        {
            Headline.Text = $"{Words.List(mainPcs)} {(mainPcs.Count == 1 ? "is" : "are")} looking after this PC";
            Message.Text = _host.Activity is { } activity ? $"Right now: {activity.ToLowerInvariant()}." : "It can do the jobs in Utility Suite, and sees the names of the files and apps they're about. It can't see your screen or what's in your files.";
            MainButton.Content = "Disconnect";
        }
        else
        {
            Headline.Text = code != null || allowed.Count == 0 ? "Add this PC to your main PC" : "Ready";
            Message.Text = code != null ? "On your main PC, open Utility Suite, choose My PCs, and click Add a PC. Then type in the code below."
                : allowed.Count == 0 ? "To let your main PC look after this one, click Show a code."
                : "Your main PC can connect whenever this one is on and you're signed in.";
        }

        MainButton.Visibility = _host.IsPaused || mainPcs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        CodeCard.Visibility = code != null ? Visibility.Visible : Visibility.Collapsed;
        CodeText.Text = code == null ? "" : PairingCode.Display(code);
        CodeNote.Text = $"This PC is called {Environment.MachineName}. Only give this code to someone you trust.";
        CodeButton.Content = code != null ? "Hide the code" : "Show a code";
        CodeButton.Visibility = _host.IsPaused ? Visibility.Collapsed : Visibility.Visible;

        // Only replaced when it's different, so a button isn't taken away just as it's being clicked.
        if (Allowed.ItemsSource is not List<AllowedPc> shown || !shown.SequenceEqual(allowed)) Allowed.ItemsSource = allowed;
        AllowedPart.Visibility = allowed.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        _clock.IsEnabled = code != null;

        // Tell whoever is here, without taking the keyboard away from what they're doing.
        if (mainPcs.Count > 0 && !_isConnected && !IsVisible)
        {
            ShowActivated = false;
            WindowState = WindowState.Normal;
            Show();
        }

        _isConnected = mainPcs.Count > 0;
    }

    private void Main_Click(object sender, RoutedEventArgs e)
    {
        if (_host.IsPaused) _host.Resume();
        else _host.Pause();
    }

    private void Code_Click(object sender, RoutedEventArgs e)
    {
        if (_host.Code != null) _host.HideCode();
        else _host.ShowCode();
    }

    private void Forget_Click(object sender, RoutedEventArgs e)
    {
        var mainPc = (AllowedPc)((FrameworkElement)sender).DataContext;
        if (ConfirmDialog.Ask($"Remove {mainPc.Name}?", "It can't look after this PC any more, unless you add it again with a new code.", "Remove")) _host.Forget(mainPc);
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var screen = SystemParameters.WorkArea;
        Left = screen.Right - ActualWidth - 16;
        Top = screen.Bottom - ActualHeight - 16;
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_isStopping) return;

        e.Cancel = true;
        _host.HideCode(); // nobody can see it any more, so it shouldn't work any more
        Hide();
    }

    public void Stop()
    {
        _isStopping = true;
        _host.Dispose();
        Application.Current.Shutdown();
    }
}
