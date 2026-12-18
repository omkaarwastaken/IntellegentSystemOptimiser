using System;
using System.IO;

namespace UtilitySuite.Shared.Common
{
    // Windows looks for a bare name like "powershell.exe" in this program's own folder before it looks in
    // System32. If someone runs this tool from Downloads, a planted "dism.exe" sitting next to it would be
    // started instead of the real one - with administrator rights, during a repair. Always resolving to the
    // full System32 path closes that off.
    public static class SystemTools
    {
        public static string Resolve(string fileName)
        {
            if (Path.IsPathRooted(fileName)) return fileName;

            var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var name = fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? fileName : fileName + ".exe";

            var path = string.Equals(name, "powershell.exe", StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(system, "WindowsPowerShell", "v1.0", name)
                : Path.Combine(system, name);

            return File.Exists(path)
                ? path
                : throw new FileNotFoundException($"Windows tool not found: {name}", path);
        }
    }
}