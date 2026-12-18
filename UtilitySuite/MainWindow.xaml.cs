using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Pages;

namespace UtilitySuite;

public partial class MainWindow : Window
{
    private readonly HomePage _home = new();
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();
        ShowHome();
    }

    public static MainWindow Current => (MainWindow)Application.Current.MainWindow;

    // While something is being changed, don't let the user wander off half-way through.
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            _isBusy = value;
            BackButton.IsEnabled = !value;
        }
    }

    public void Open(string title, UserControl page)
    {
        PageTitle.Text = title;
        Header.Visibility = Visibility.Visible;
        PageHost.Content = page;
    }

    private void ShowHome()
    {
        Header.Visibility = Visibility.Collapsed;
        _home.Refresh();
        PageHost.Content = _home;
    }

    private void Back_Click(object sender, RoutedEventArgs e) => ShowHome();

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!IsBusy) return;

        e.Cancel = true;
        ConfirmDialog.Tell("Nearly there", "We're still finishing what you asked for. Please wait a moment, then close the window.");
    }
}
