using System.Net;
using System.Windows;
using System.Windows.Threading;
using UtilitySuite.Remote;
using UtilitySuite.Services;

namespace UtilitySuite;

public partial class App : Application
{
    private Mutex? _onlyHelper; // kept for as long as the helper runs, so there's never a second one

    // What to open. Only the tests set this, to try one window on its own.
    public Action? Open { get; init; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnexpectedError;

        if (Open != null)
        {
            Open();
            return;
        }

        switch (e.Args)
        {
            // The two jobs that need administrator rights. The app starts itself this way - see Elevation.
            case [RepairWindow.AdministratorCommand]:
                new RepairWindow().Show();
                break;

            case [StartUpService.AdministratorCommand, ..]:
                Shutdown(StartUpService.ApplyAsAdministrator(e.Args) ? 0 : 1);
                break;

            // Keeps running out of sight, on a PC that's being looked after from another one.
            case [HelperSetup.Command]:
                _onlyHelper = new Mutex(initiallyOwned: true, @"Local\UtilitySuite.Helper", out var isOnly);
                if (!isOnly)
                {
                    Shutdown();
                    break;
                }

                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var store = RemoteStore.ForThisUser;
                var helper = new HelperWindow(store, new HelperHost(store, new HelperPc(), IPAddress.IPv6Any));
                HelperSignals.Listen(
                    show: () => Dispatcher.BeginInvoke(helper.ShowForSetUp),
                    stop: () => Dispatcher.BeginInvoke(helper.Stop));
                helper.Start();
                break;

            default:
                new MainWindow().Show();
                break;
        }
    }

    private void OnUnexpectedError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ConfirmDialog.Tell("Something didn't work",
            $"Sorry, that didn't go as planned. Please try again.\n\nIf you ask someone for help, show them this: {e.Exception.Message}");
    }
}
