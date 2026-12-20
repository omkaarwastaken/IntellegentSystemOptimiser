using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Pages;
using UtilitySuite.Remote;
using UtilitySuite.Services;

namespace UtilitySuite;

public partial class MainWindow : Window
{
    private readonly Dictionary<Pc, HomePage> _homes = [];
    private readonly Stack<(string Title, UserControl Page)> _pages = new();
    private readonly List<Pc> _changing = [];
    private MyPcsPage? _myPcs;

    public MainWindow()
    {
        InitializeComponent();
        Open("", HomeOf(ThisPc.Current));
    }

    public static MainWindow Current => (MainWindow)Application.Current.MainWindow;

    public void Open(string title, UserControl page)
    {
        _pages.Push((title, page));
        ShowTop();
    }

    public void OpenMyPcs() => Open("My PCs", _myPcs ??= new MyPcsPage());

    public void OpenPc(Pc pc)
    {
        if (pc.IsThisPc) ReturnHome();
        else Open(pc.Name, HomeOf(pc));
    }

    // Marks a PC as being changed until the result is disposed.
    public IDisposable Changing(Pc pc, string what) => new Change(this, pc, what);

    private HomePage HomeOf(Pc pc)
    {
        if (!_homes.TryGetValue(pc, out var home)) _homes[pc] = home = new HomePage(pc);
        return home;
    }

    private void ReturnHome()
    {
        while (_pages.Count > 1) _pages.Pop();
        ShowTop();
    }

    private void ShowTop()
    {
        var (title, page) = _pages.Peek();
        PageTitle.Text = title;
        Header.Visibility = _pages.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        (page as HomePage)?.Refresh();
        PageHost.Content = page;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        _pages.Pop();
        ShowTop();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_changing.Count == 0) return;

        e.Cancel = true;
        ConfirmDialog.Tell("Nearly there", "We're still finishing what you asked for. Please wait a moment, then close the window.");
    }

    // While something is being changed on their only PC, don't let the user wander off half-way through. Someone who looks
    // after several can go and do something for another one.
    private void UpdateBack() => BackButton.IsEnabled = _changing.Count == 0 || MyPcs.Current.Others.Count > 0;

    private sealed class Change : IDisposable
    {
        private readonly MainWindow _window;
        private readonly Pc _pc;

        public Change(MainWindow window, Pc pc, string what)
        {
            (_window, _pc) = (window, pc);
            pc.Activity = what;
            window._changing.Add(pc);
            window.UpdateBack();
        }

        public void Dispose()
        {
            _window._changing.Remove(_pc);
            if (!_window._changing.Contains(_pc)) _pc.Activity = null;
            _window.UpdateBack();
        }
    }
}
