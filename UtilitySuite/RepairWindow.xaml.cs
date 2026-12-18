using System.ComponentModel;
using System.Windows;
using IntellegentSystemOptimiser.Repair;
using IntellegentSystemOptimiser.Safety;
using UtilitySuite.Services;

namespace UtilitySuite;

// Runs in the administrator copy of the app and does exactly one thing: Windows' own repair tools (DISM, then
// SFC), after saving a restore point.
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
        StepText.Text = "Step 1 of 4: Saving a restore point, in case you want to go back";
        await Task.Run(() => new RestorePointService().TryCreateRestorePoint("Utility Suite - before repairing Windows"));

        var progress = new Progress<RepairPhase>(phase => StepText.Text = phase switch
        {
            RepairPhase.ScanHealth => "Step 2 of 4: Looking for damaged Windows files",
            RepairPhase.RestoreHealth => "Step 3 of 4: Getting fresh copies from Microsoft if any are needed",
            _ => "Step 4 of 4: Checking everything one last time"
        });

        var report = await Task.Run(() => new WindowsRepairWorkflowService(new CbsLogParser()).RunAsync(progress: progress));
        _isRunning = false;

        var stillDamaged = report.AllFindings.Any(finding => finding.Category == RepairFindingCategory.StillBroken);
        if (report.IsSuccessful && !stillDamaged)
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
