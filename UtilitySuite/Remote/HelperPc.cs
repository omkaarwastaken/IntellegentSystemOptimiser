using UtilitySuite.Services;

namespace UtilitySuite.Remote;

// This PC, as the helper sees it. Nobody may be sitting here to answer Windows' permission question, so the jobs that need
// it use the permission that was given when the helper was switched on.
public sealed class HelperPc : ThisPc
{
    public override Task<StartUpScan> ScanStartUpAsync() => Task.Run(() => StartUpService.Scan(asksPermission: false));

    public override Task<PermissionResult> SetStartUpAsync(StartUpApp app, bool on) => StartUpService.NeedsPermission(app.Entry!)
        ? AdministratorJobs.RunAsync(AdministratorJobs.SetStartUp, StartUpService.AdministratorArguments(app, on))
        : base.SetStartUpAsync(app, on);

    public override Task<PermissionResult> RunRepairAsync(IProgress<string> step) =>
        AdministratorJobs.RunAsync(AdministratorJobs.Repair, progress: step);
}
