using System;
using System.IO;
using System.Runtime.InteropServices;

namespace IntellegentSystemOptimiser.Startup.Validation
{
    // Works out which program a start-up entry really launches. Returns null whenever it isn't certain.
    public static class StartupTarget
    {
        // Run entries are command lines, not paths: "C:\Program Files\App\app.exe" --hidden, with or without
        // the quotes.
        public static string? FromCommand(string? command)
        {
            if (string.IsNullOrWhiteSpace(command)) return null;

            var text = Environment.ExpandEnvironmentVariables(command).Trim();

            if (text[0] == '"')
            {
                var closingQuote = text.IndexOf('"', 1);
                return closingQuote > 1 ? ExistingProgram(text[1..closingQuote]) : null;
            }

            // Without quotes, C:\Program Files\App\app.exe could stop at any space. Try each in turn, shortest
            // first, which is also how Windows resolves it.
            for (var end = text.IndexOf(' '); end >= 0; end = text.IndexOf(' ', end + 1))
            {
                if (ExistingProgram(text[..end]) is { } program) return program;
            }

            return ExistingProgram(text);
        }

        public static string? FromStartupFolderItem(string path)
        {
            if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return ExistingProgram(path);

            object? shell = null;
            object? shortcut = null;
            try
            {
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return null;

                shell = Activator.CreateInstance(shellType);
                shortcut = ((dynamic)shell!).CreateShortcut(path);
                return ExistingProgram((string)((dynamic)shortcut!).TargetPath);
            }
            catch
            {
                return null;
            }
            finally
            {
                if (shortcut != null) Marshal.FinalReleaseComObject(shortcut);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }

        private static string? ExistingProgram(string path)
        {
            if (!Path.IsPathFullyQualified(path)) return null;
            if (File.Exists(path)) return Path.GetFullPath(path);
            return File.Exists(path + ".exe") ? Path.GetFullPath(path + ".exe") : null;
        }
    }
}