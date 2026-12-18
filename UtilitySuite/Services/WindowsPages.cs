using System.Diagnostics;
using System.IO;

namespace UtilitySuite.Services;

// Opens parts of Windows that the user may want to go to next.
public static class WindowsPages
{
    public static void OpenRecycleBin() => Process.Start(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
        "shell:RecycleBinFolder");

    public static void OpenDeviceUpdates() => Open("ms-settings:windowsupdate-optionalupdates");

    public static void OpenVirusScan() => Open("windowsdefender://threat");

    private static void Open(string address) =>
        Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
}
