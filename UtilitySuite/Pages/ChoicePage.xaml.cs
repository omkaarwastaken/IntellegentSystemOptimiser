using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using UtilitySuite.Services;

namespace UtilitySuite.Pages;

// The layout shared by every "tick what you want, then press the button" page, so the user only has to learn it
// once. Each page supplies the words, what to list and what the button does.
public abstract partial class ChoicePage : UserControl
{
    private IReadOnlyList<Choice> _items = [];
    private Action? _bannerAction;

    protected ChoicePage(Pc pc)
    {
        Pc = pc;
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (!IsWorking) await TryAsync(() => LoadAsync(lookAgain: false));
        };
    }

    // True while this page is waiting for something. If the user leaves in the meantime, they come back to this same page.
    public bool IsWorking { get; private set; }

    // The PC this page is about, which isn't always the one we're running on.
    protected Pc Pc { get; }

    protected IReadOnlyList<Choice> Selected => _items.Where(item => item.IsSelected).ToList();

    protected abstract Task LoadAsync(bool lookAgain);

    protected abstract Task ActAsync();

    // What the main button says right now, and whether there's anything for it to do.
    protected abstract (string Text, bool Enabled) DescribeAction();

    protected void ShowItems(IReadOnlyList<Choice> items, string emptyText)
    {
        foreach (var item in _items) item.PropertyChanged -= Item_Changed;
        foreach (var item in items) item.PropertyChanged += Item_Changed;
        _items = items;

        List.ItemsSource = items;
        EmptyText.Text = emptyText;
        Show(Empty, items.Count == 0 && Extra.Content == null);
        UpdateAction();
    }

    protected void UpdateAction()
    {
        var (text, enabled) = DescribeAction();
        ActionButton.Content = text;
        ActionButton.IsEnabled = enabled;
        Show(ActionButton, _items.Count > 0 || Extra.Content != null);
    }

    protected void ShowBanner(string text, string? buttonText = null, Action? action = null)
    {
        BannerText.Text = text;
        BannerButton.Content = buttonText;
        _bannerAction = action;
        Show(BannerButton, buttonText != null);
        Show(Banner, true);
    }

    // How something the user asked for turned out. Also shown in My PCs, in case they've gone there in the meantime.
    protected void ShowResult(string text, string? buttonText = null, Action? action = null)
    {
        ShowBanner(text, buttonText, action);
        Pc.LastMessage = text;
    }

    // Runs slow work without freezing the window, showing what's happening in the meantime.
    protected async Task<T> WorkAsync<T>(string message, Func<Task<T>> work, bool isChangingThings = false)
    {
        BusyText.Text = message;
        Show(Busy, true);
        Show(Main, false);
        Show(Footer, false);
        IsWorking = true;

        try
        {
            using (isChangingThings ? MainWindow.Current.Changing(Pc, message) : null) return await work();
        }
        finally
        {
            IsWorking = false;
            Show(Busy, false);
            Show(Main, true);
            Show(Footer, true);
        }
    }

    protected static void Show(UIElement element, bool visible) =>
        element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    private void Item_Changed(object? sender, PropertyChangedEventArgs e) => UpdateAction();

    private void Banner_Click(object sender, RoutedEventArgs e) => _bannerAction?.Invoke();

    private async void Action_Click(object sender, RoutedEventArgs e) => await TryAsync(ActAsync);

    private async void LookAgain_Click(object sender, RoutedEventArgs e)
    {
        Show(Banner, false);
        await TryAsync(() => LoadAsync(lookAgain: true));
    }

    private async Task TryAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (PcException ex)
        {
            ShowResult(ex.Message);
        }
    }
}
