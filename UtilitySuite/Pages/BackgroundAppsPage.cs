using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public sealed class BackgroundAppsPage : ChoicePage
{
    public BackgroundAppsPage(Pc pc) : base(pc)
    {
        Intro.Text = "These apps are running with no window open and don't seem to be doing anything. Closing one can free up memory. It isn't removed, and you can open it again whenever you like.";
    }

    private List<BackgroundApp> SelectedApps => Selected.Cast<BackgroundApp>().ToList();

    protected override async Task LoadAsync(bool lookAgain)
    {
        if (lookAgain) Pc.Results.BackgroundApps = null;
        Pc.Results.BackgroundApps ??= await WorkAsync("Watching the apps for half a minute to see which ones aren't being used…", Pc.ScanBackgroundAppsAsync);
        Pc.Refreshed(Area.BackgroundApps);
        ShowItems(Pc.Results.BackgroundApps, "No unused apps are running.");

        if (Pc.Results.BackgroundApps.Any(app => app.Warning != null))
        {
            const string Advice = "We couldn't confirm who made one or more of these apps. That's often harmless, but a virus scan will tell you for sure.";
            if (Pc.IsThisPc) ShowBanner(Advice, "Open virus scan", WindowsPages.OpenVirusScan);
            else ShowBanner(Advice);
        }
    }

    protected override (string, bool) DescribeAction() => Selected.Count switch
    {
        0 => ("Close apps", false),
        var count => ($"Close {Words.Count(count, "app")}", true)
    };

    protected override async Task ActAsync()
    {
        var apps = SelectedApps;
        if (!ConfirmDialog.Ask($"Close {Words.Count(apps.Count, "app")}?",
                $"We'll ask {Words.List(apps.Select(app => app.Name).ToList())} to close.", "Close", pc: Pc))
        {
            return;
        }

        var stillRunning = await WorkAsync("Closing…", () => Pc.CloseAppsAsync(apps, force: false), isChangingThings: true);

        // Stopping an app that didn't close by itself can lose work, so that's always a separate question.
        if (stillRunning.Count > 0 && ConfirmDialog.Ask("Stop them anyway?",
                $"{Words.List(stillRunning.Select(app => app.Name).ToList())} didn't close by {(stillRunning.Count == 1 ? "itself" : "themselves")}.\n\n" +
                "Stopping an app straight away can interrupt something it's doing, like a download or a backup. If you're not sure, leave it running.",
                "Stop anyway", "Leave running", Pc))
        {
            stillRunning = await WorkAsync("Stopping…", () => Pc.CloseAppsAsync(stillRunning, force: true), isChangingThings: true);
        }

        var closed = apps.Except(stillRunning).ToList();
        Pc.Results.BackgroundApps = Pc.Results.BackgroundApps?.Except(closed).ToList() ?? stillRunning;
        ShowItems(Pc.Results.BackgroundApps, "No unused apps are running.");

        ShowResult((closed.Count > 0 ? $"{Words.Count(closed.Count, "app")} closed. " : "")
            + (stillRunning.Count > 0 ? $"{Words.List(stillRunning.Select(app => app.Name).ToList())} {(stillRunning.Count == 1 ? "is" : "are")} still running." : ""));
    }
}
