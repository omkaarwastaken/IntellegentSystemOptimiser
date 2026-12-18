namespace UtilitySuite.Services;

// The latest results, so opening a page after "Check my PC" doesn't make the user wait a second time. Null means
// not checked yet. Safety never depends on these being fresh: everything is verified again before it's changed.
public static class PcCheck
{
    public static CleanUpScan? CleanUp { get; set; }
    public static StartUpScan? StartUp { get; set; }
    public static List<BackgroundApp>? BackgroundApps { get; set; }
    public static List<ExtraApp>? ExtraApps { get; set; }
    public static List<HealthItem>? Health { get; set; }
}
