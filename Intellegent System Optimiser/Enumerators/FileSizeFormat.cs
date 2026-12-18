using System;
using System.Globalization;

namespace IntellegentSystemOptimiser.Enumerators
{
    public static class FileSizeFormat
    {
        public static string Human(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return string.Format(CultureInfo.InvariantCulture, "{0:0.##} {1}", len, sizes[order]);
        }
    }
}
