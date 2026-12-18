using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public partial class StartUpPage : UserControl
{
    public StartUpPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        // Quick to read, and may have been changed in Windows Settings, so always look afresh.
        var scan = await Task.Run(StartUpService.Scan);
        PcCheck.StartUp = scan;

        Busy.Visibility = Visibility.Collapsed;
        Apps.ItemsSource = scan.Apps;
        ProtectedNote.Text = (scan.Apps.Count == 0 ? "No extra apps open when you turn on your PC. " : "")
            + (scan.ProtectedCount > 0
                ? $"{Words.Count(scan.ProtectedCount, "other item isn't", "other items aren't")} shown, because your PC may need {(scan.ProtectedCount == 1 ? "it" : "them")} or we couldn't tell what {(scan.ProtectedCount == 1 ? "it is" : "they are")}."
                : "");
    }

    private async void Switch_Click(object sender, RoutedEventArgs e)
    {
        var app = (StartUpApp)((FrameworkElement)sender).DataContext;
        var turnOn = !app.IsOn;

        Message.Visibility = Visibility.Collapsed;
        Apps.IsEnabled = false;
        var result = await StartUpService.SetAsync(app, turnOn);
        Apps.IsEnabled = true;

        // Setting this even when nothing changed puts the switch back to where it really is.
        app.IsOn = result == PermissionResult.Done ? turnOn : app.IsOn;

        if (result != PermissionResult.Done)
        {
            Message.Text = result == PermissionResult.Refused
                ? $"{app.Name} wasn't changed, because Windows wasn't given permission."
                : $"Windows didn't let us change {app.Name}.";
            Message.Visibility = Visibility.Visible;
        }
    }
}
