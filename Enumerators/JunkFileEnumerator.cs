using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace IntellegentSystemOptimiser.Enumerators
{
    public class JunkFileInfo
    {
        public string Path { get; set; } = string.Empty;
        public long Size { get; set; }
        public string SizeHuman => HumanReadableSize(Size);
        public DateTime LastModified { get; set; }

        static string HumanReadableSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return String.Format(CultureInfo.InvariantCulture, "{0:0.##} {1}", len, sizes[order]);
        }
    }

    public static class JunkFileEnumerator
    {
        // Scans common temp folders and downloads for large/old files. Read-only.
        public static List<JunkFileInfo> FindJunkFiles()
        {
            var results = new List<JunkFileInfo>();
            try
            {
                var tempDirs = new[]
                {
                    Path.GetTempPath(),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
                }.Where(d => !string.IsNullOrEmpty(d)).Distinct();

                foreach (var dir in tempDirs)
                {
                    try
                    {
                        if (!Directory.Exists(dir)) continue;

                        var files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories);
                        foreach (var fi in files)
                        {
                            try
                            {
                                var fiInfo = new FileInfo(fi);
                                // Heuristics: older than 90 days OR larger than 100 MB
                                if (fiInfo.LastWriteTime < DateTime.Now.AddDays(-90) || fiInfo.Length > 100 * 1024 * 1024)
                                {
                                    results.Add(new JunkFileInfo
                                    {
                                        Path = fiInfo.FullName,
                                        Size = fiInfo.Length,
                                        LastModified = fiInfo.LastWriteTime
                                    });
                                }
                            }
                            catch
                            {
                                // ignore individual file errors
                            }
                        }
                    }
                    catch
                    {
                        // ignore directory access errors
                    }
                }

                // sort by size desc then age
                results = results.OrderByDescending(r => r.Size).ThenBy(r => r.LastModified).Take(200).ToList();
            }
            catch
            {
                // swallow
            }

            return results;
        }
    }
}
