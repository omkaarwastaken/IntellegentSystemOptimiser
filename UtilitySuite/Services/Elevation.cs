using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace UtilitySuite.Services;

public enum PermissionResult
{
    Done,
    Refused,
    Failed
}

// The app runs without administrator rights. For the few jobs Windows reserves for administrators, it starts a
// second copy of itself that does that one job and closes, after Windows has asked the user for permission.
public static class Elevation
{
    public static bool IsAdministrator
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public static async Task<PermissionResult> RunAsync(params string[] arguments)
    {
        const int UserSaidNo = 1223;

        var startInfo = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);

        try
        {
            using var process = Process.Start(startInfo);
            if (process == null) return PermissionResult.Failed;

            await process.WaitForExitAsync();
            return process.ExitCode == 0 ? PermissionResult.Done : PermissionResult.Failed;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == UserSaidNo)
        {
            return PermissionResult.Refused;
        }
    }
}
