using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Remote;
using UtilitySuite.Services;

namespace UtilitySuite;

// One line in the list. Only a PC that's ready can be chosen.
public sealed record PcChoice(string Label, FoundPc? Ready)
{
    public bool IsReady => Ready != null;

    public override string ToString() => Label; // what a screen reader says
}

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

        var wait = TimeSpan.FromSeconds(2.5);
        var looking = Discovery.FindAsync(RemoteStore.DefaultPort, wait);
        var nearby = await NearbyPcs.FindAsync(wait);
        var me = RemoteStore.ForThisUser.Identity.Fingerprint;
        var ready = (await looking).Where(pc => pc.Fingerprint != me).ToList();
        var notSetUp = NearbyPcs.NotSetUp(nearby, ready);

        Found.ItemsSource = ready.Select(pc => new PcChoice(pc.Name, pc))
            .Concat(notSetUp.Select(name => new PcChoice($"{name} (found, but not set up yet)", null))).ToList();
        if (ready.Count > 0 && Address.Text.Length == 0) Found.SelectedIndex = 0;
        FoundNote.Text = NearbyPcs.Advice(ready.Count, notSetUp);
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

    private string? Chosen => Found.SelectedItem is PcChoice { Ready: { } pc } ? pc.Address : Address.Text.Trim() is { Length: > 0 } typed ? typed : null;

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
