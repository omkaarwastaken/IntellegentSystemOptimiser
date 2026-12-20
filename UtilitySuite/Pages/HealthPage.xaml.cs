using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public partial class HealthPage : UserControl
{
    private readonly Pc _pc;

    public HealthPage(Pc pc)
    {
        _pc = pc;
        InitializeComponent();
        if (!pc.IsThisPc) Intro.Text = $"Here's how {pc.Name} has been doing. This page only looks; it never changes anything.";

        Loaded += async (_, _) =>
        {
            try
            {
                Items.ItemsSource = _pc.Results.Health ??= await _pc.CheckHealthAsync();
                _pc.Refreshed(Area.Health);
            }
            catch (PcException ex)
            {
                Items.ItemsSource = new[] { new HealthItem("Couldn't check", HealthLevel.Unknown, ex.Message) };
            }

            Busy.Visibility = Visibility.Collapsed;
        };
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        UpdateProgress.Visibility = Visibility.Visible;
        UpdateText.Text = "Asking Windows Update. This can take a few minutes.";

        DeviceUpdates updates;
        try
        {
            updates = await _pc.CheckDeviceUpdatesAsync();
        }
        catch (PcException ex)
        {
            updates = new DeviceUpdates(new HealthItem("Device updates", HealthLevel.Unknown, ex.Message), HasUpdates: false);
        }

        UpdateCard.Visibility = Visibility.Collapsed;
        UpdateResult.Content = updates.Result;
        UpdateResult.Visibility = Visibility.Visible;

        // Windows Update can only be opened on the PC itself.
        OpenUpdatesButton.Visibility = updates.HasUpdates && _pc.IsThisPc ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenUpdates_Click(object sender, RoutedEventArgs e) => WindowsPages.OpenDeviceUpdates();
}
