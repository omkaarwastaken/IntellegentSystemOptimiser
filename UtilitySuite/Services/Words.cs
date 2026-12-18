using System.Globalization;

namespace UtilitySuite.Services;

// Small helpers for writing numbers the way people say them.
public static class Words
{
    public static string Count(int number, string singular, string? plural = null) =>
        $"{number.ToString("N0", CultureInfo.CurrentCulture)} {(number == 1 ? singular : plural ?? singular + "s")}";

    public static string Size(long bytes)
    {
        const double Mb = 1024 * 1024;
        const double Gb = Mb * 1024;

        if (bytes >= Gb) return $"{(bytes / Gb).ToString("0.0", CultureInfo.CurrentCulture)} GB";
        if (bytes >= Mb) return $"{(bytes / Mb).ToString("N0", CultureInfo.CurrentCulture)} MB";
        return "less than 1 MB";
    }

    public static string Ago(DateTime when)
    {
        var days = (DateTime.Now - when).TotalDays;
        return days switch
        {
            < 1 => "today",
            < 2 => "yesterday",
            < 60 => $"{(int)days} days ago",
            < 365 => $"{(int)(days / 30)} months ago",
            < 730 => "over a year ago",
            _ => $"over {(int)(days / 365)} years ago"
        };
    }

    // "A, B and 3 more"
    public static string List(IReadOnlyCollection<string> names, int show = 3)
    {
        var shown = names.Take(show).ToList();
        if (names.Count > show) return $"{string.Join(", ", shown)} and {names.Count - show} more";
        return shown.Count < 2 ? string.Concat(shown) : $"{string.Join(", ", shown.SkipLast(1))} and {shown[^1]}";
    }
}
