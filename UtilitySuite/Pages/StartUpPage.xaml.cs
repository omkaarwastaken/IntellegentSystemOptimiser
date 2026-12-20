using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public partial class StartUpPage : UserControl
{
    private readonly Pc _pc;

    public StartUpPage(Pc pc)
    {
        _pc = pc;
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        StartUpScan scan;
        try
        {
            // Quick to read, and may have been changed in Windows Settings, so always look afresh.
            scan = await _pc.ScanStartUpAsync();
        }
        catch (PcException ex)
        {
            ShowMessage(ex.Message);
            return;
        }
        finally
        {
            Busy.Visibility = Visibility.Collapsed;
        }

        _pc.Results.StartUp = scan;
        _pc.Refreshed(Area.StartUp);

        Apps.ItemsSource = scan.Apps;
        ProtectedNote.Text = (scan.Apps.Count == 0 ? "No extra apps open when the PC is turned on. " : "")
            + (scan.ProtectedCount > 0
                ? $"{Words.Count(scan.ProtectedCount, "other item isn't", "other items aren't")} shown, because the PC may need {(scan.ProtectedCount == 1 ? "it" : "them")} or we couldn't tell what {(scan.ProtectedCount == 1 ? "it is" : "they are")}."
                : "");
    }

    private async void Switch_Click(object sender, RoutedEventArgs e)
    {
        var app = (StartUpApp)((FrameworkElement)sender).DataContext;
        var turnOn = !app.IsOn;

        Message.Visibility = Visibility.Collapsed;
        Apps.IsEnabled = false;

        string? problem;
        try
        {
            problem = await _pc.SetStartUpAsync(app, turnOn) switch
            {
                PermissionResult.Done => null,
                PermissionResult.Refused when !_pc.IsThisPc => $"{app.Name} wasn't changed. On that PC, open My PCs and switch \"Let another PC look after this one\" off and on again.",
                PermissionResult.Refused => $"{app.Name} wasn't changed, because Windows wasn't given permission.",
                _ => $"Windows didn't let us change {app.Name}."
            };
        }
        catch (PcException ex)
        {
            problem = ex.Message;
        }

        Apps.IsEnabled = true;

        // Setting this even when nothing changed puts the switch back to where it really is.
        app.IsOn = problem == null ? turnOn : app.IsOn;
        _pc.Refreshed(Area.StartUp);
        if (problem != null) ShowMessage(problem);
    }

    private void ShowMessage(string text)
    {
        Message.Text = text;
        Message.Visibility = Visibility.Visible;
    }
}
