using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public partial class HealthPage : UserControl
{
    public HealthPage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            Items.ItemsSource = PcCheck.Health ??= await Task.Run(HealthService.Check);
            Busy.Visibility = Visibility.Collapsed;
        };
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        UpdateProgress.Visibility = Visibility.Visible;
        UpdateText.Text = "Asking Windows Update. This can take a few minutes.";

        var (result, hasUpdates) = await Task.Run(HealthService.CheckDeviceUpdates);

        UpdateCard.Visibility = Visibility.Collapsed;
        UpdateResult.Content = result;
        UpdateResult.Visibility = Visibility.Visible;
        OpenUpdatesButton.Visibility = hasUpdates ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenUpdates_Click(object sender, RoutedEventArgs e) => WindowsPages.OpenDeviceUpdates();
}
