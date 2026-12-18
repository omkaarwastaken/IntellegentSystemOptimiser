using System.Diagnostics;
using System.IO;
using UtilitySuite.Shared.ProcessSafety;

namespace UtilitySuite.Services;

// The name and maker of a program as a person would know them: "Discord", not "Update.exe".
public sealed record AppDetails(string Name, string? Maker)
{
    public static AppDetails For(string? programPath, string fallbackName)
    {
        if (programPath == null || !File.Exists(programPath)) return new AppDetails(fallbackName, null);

        var info = FileVersionInfo.GetVersionInfo(programPath);
        return new AppDetails(
            Clean(info.ProductName) ?? Clean(info.FileDescription) ?? fallbackName,
            Clean(ProtectedSoftware.GetMaker(programPath)));
    }

    private static string? Clean(string? text)
    {
        var cleaned = text?.Replace("®", "").Replace("™", "").Replace("(R)", "").Replace("(TM)", "").Trim();
        return string.IsNullOrEmpty(cleaned) ? null : cleaned;
    }
}
