using System.Security.Principal;
using UtilitySuite.Remote;

namespace UtilitySuite;

public static class Program
{
    [STAThread]
    public static int Main(string[] arguments)
    {
        switch (arguments)
        {
            // Two jobs that Windows runs without a screen. See HelperSetup and AdministratorJobs.
            case [HelperSetup.AdministratorCommand, ..]:
                return HelperSetup.ApplyAsAdministrator(arguments) ? 0 : 1;

            case [AdministratorJobs.Command, var user]:
                AdministratorJobs.ServeAsync(new SecurityIdentifier(user)).GetAwaiter().GetResult();
                return 0;

            default:
                var app = new App();
                app.InitializeComponent();
                return app.Run();
        }
    }
}
