using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Remote;
using UtilitySuite.Services;

namespace UtilitySuite;

public partial class AddPcDialog : Window
{
    private readonly MyPcs _pcs;
    private bool _isAdding;
    private RemotePc? _added;

    private AddPcDialog(MyPcs pcs)
    {
        InitializeComponent();
        _pcs = pcs;
        Owner = Application.Current.MainWindow;
        UpdateAdd();
        Loaded += async (_, _) => await LookAsync();
    }

    // Returns the PC that was added, or null if the user changed their mind.
    public static RemotePc? Show(MyPcs pcs)
    {
        var dialog = new AddPcDialog(pcs);
        dialog.ShowDialog();
        return dialog._added;
    }

    private async Task LookAsync()
    {
        LookButton.IsEnabled = false;
        FoundNote.Text = "Looking for PCs on your network…";

        var found = await Discovery.FindAsync(RemoteStore.DefaultPort, TimeSpan.FromSeconds(2.5));
        var me = RemoteStore.ForThisUser.Identity.Fingerprint;
        var others = found.Where(pc => pc.Fingerprint != me).ToList();

        Found.ItemsSource = others;
        if (others.Count > 0 && Address.Text.Length == 0) Found.SelectedIndex = 0;
        FoundNote.Text = others.Count > 0
            ? "Not in the list? Type its name or address instead:"
            : "None found yet. Check that it's switched on there and on the same network, then look again. Or type its name or address:";
        LookButton.IsEnabled = true;
    }

    private async void Look_Click(object sender, RoutedEventArgs e) => await LookAsync();

    private void Found_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Found.SelectedItem != null) Address.Text = "";
        UpdateAdd();
    }

    private void Input_Changed(object sender, TextChangedEventArgs e)
    {
        if (ReferenceEquals(sender, Address) && Address.Text.Length > 0) Found.SelectedItem = null;
        UpdateAdd();
    }

    private string? Chosen => Found.SelectedItem is FoundPc pc ? pc.Address : Address.Text.Trim() is { Length: > 0 } typed ? typed : null;

    private void UpdateAdd()
    {
        if (AddButton == null) return; // still being set up
        AddButton.IsEnabled = !_isAdding && Chosen != null && PairingCode.Read(Code.Text) != null;
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        if (Chosen is not { } address || PairingCode.Read(Code.Text) is not { } code) return;

        SetAdding(true);
        Problem.Visibility = Visibility.Collapsed;
        try
        {
            _added = await _pcs.AddAsync(address, code, NameBox.Text);
        }
        catch (PcException ex)
        {
            Problem.Text = ex.Message;
            Problem.Visibility = Visibility.Visible;
        }

        SetAdding(false);
        if (_added != null) Close();
    }

    private void SetAdding(bool isAdding)
    {
        _isAdding = isAdding;
        Progress.Visibility = isAdding ? Visibility.Visible : Visibility.Hidden;
        CancelButton.IsEnabled = !isAdding;
        UpdateAdd();
    }

    // It only takes a moment, and leaving half-way could add a PC without the user knowing.
    private void Window_Closing(object? sender, CancelEventArgs e) => e.Cancel = _isAdding;
}
