using System.ComponentModel;
using System.Windows;
using UtilitySuite.Services;

namespace UtilitySuite;

// Runs in the administrator copy of the app and does exactly one thing: repair Windows.
public partial class RepairWindow : Window
{
    public const string AdministratorCommand = "--repair";

    private bool _isRunning;

    public RepairWindow()
    {
        InitializeComponent();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (!Elevation.IsAdministrator)
        {
            Finish("Windows needs your permission", "Open Utility Suite and choose \"Repair Windows\" to start the repair.", succeeded: false);
            return;
        }

        _isRunning = true;
        var fixedEverything = await WindowsRepair.RunAsync(new Progress<string>(step => StepText.Text = step));
        _isRunning = false;

        if (fixedEverything)
        {
            Finish("All done", "Windows has checked its files and fixed anything it needed to. Restart your PC when it suits you.", succeeded: true);
        }
        else
        {
            Finish("Windows couldn't fix everything",
                "Restart your PC, make sure it's connected to the internet, and try once more. If this keeps happening, it's worth asking someone for help.",
                succeeded: false);
        }
    }

    private void Finish(string headline, string message, bool succeeded)
    {
        Headline.Text = headline;
        Message.Text = message;
        Progress.Visibility = Visibility.Collapsed;
        StepText.Visibility = Visibility.Collapsed;
        CloseButton.Visibility = Visibility.Visible;
        Environment.ExitCode = succeeded ? 0 : 1;
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_isRunning) return;

        // Stopping these tools half-way could leave Windows partly repaired.
        e.Cancel = true;
        ConfirmDialog.Tell("Still repairing", "Please leave this window open until the repair has finished. You can minimise it and carry on using your PC.");
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown(Environment.ExitCode);
    }
}
