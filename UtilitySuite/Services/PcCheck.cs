namespace UtilitySuite.Services;

// The latest results for one PC, so opening a page after a check doesn't make the user wait a second time. Null means
// not checked yet. Safety never depends on these being fresh: everything is verified again before it's changed.
public sealed class PcCheck
{
    public CleanUpScan? CleanUp { get; set; }
    public StartUpScan? StartUp { get; set; }
    public List<BackgroundApp>? BackgroundApps { get; set; }
    public List<ExtraApp>? ExtraApps { get; set; }
    public List<HealthItem>? Health { get; set; }

    public void Clear()
    {
        CleanUp = null;
        StartUp = null;
        BackgroundApps = null;
        ExtraApps = null;
        Health = null;
    }
}
