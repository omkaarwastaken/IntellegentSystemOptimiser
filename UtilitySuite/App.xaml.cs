using System.Windows;
using System.Windows.Threading;
using UtilitySuite.Services;

namespace UtilitySuite;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnexpectedError;

        switch (e.Args)
        {
            // The two jobs that need administrator rights. The app starts itself this way - see Elevation.
            case [RepairWindow.AdministratorCommand]:
                new RepairWindow().Show();
                break;

            case [StartUpService.AdministratorCommand, ..]:
                Shutdown(StartUpService.ApplyAsAdministrator(e.Args) ? 0 : 1);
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
