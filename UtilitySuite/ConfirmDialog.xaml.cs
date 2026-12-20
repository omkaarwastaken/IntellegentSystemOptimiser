using System.Windows;
using UtilitySuite.Services;

namespace UtilitySuite;

// Every question the app asks looks the same: what will happen, then two clearly worded buttons.
public partial class ConfirmDialog : Window
{
    private ConfirmDialog(string question, string explanation, string yes, string? no, Pc? pc = null)
    {
        InitializeComponent();

        // So nobody changes one PC while thinking of another.
        if (pc is { IsThisPc: false })
        {
            Where.Text = $"On {pc.Name}";
            Where.Visibility = Visibility.Visible;
        }

        Question.Text = question;
        Explanation.Text = explanation;
        YesButton.Content = yes;

        if (no == null)
        {
            NoButton.Visibility = Visibility.Collapsed;
            YesButton.IsDefault = true;
            YesButton.IsCancel = true;
        }
        else
        {
            // Pressing Enter or Escape by accident always takes the choice that changes nothing.
            NoButton.Content = no;
            NoButton.IsDefault = true;
            Loaded += (_, _) => NoButton.Focus();
        }

        Owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive && window != this)
            ?? (Application.Current.MainWindow is { IsLoaded: true } main ? main : null);
        WindowStartupLocation = Owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
    }

    public static bool Ask(string question, string explanation, string yes, string no = "Cancel", Pc? pc = null) =>
        new ConfirmDialog(question, explanation, yes, no, pc).ShowDialog() == true;

    public static void Tell(string title, string message) =>
        new ConfirmDialog(title, message, "OK", no: null).ShowDialog();

    private void Yes_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
