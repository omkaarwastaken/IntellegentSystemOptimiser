using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public sealed class ExtraAppsPage : ChoicePage
{
    public ExtraAppsPage()
    {
        Intro.Text = "These came with Windows, and Windows works fine without them. If you use one, or you're not sure what it is, just leave it. You can usually get an app back from the Microsoft Store.";
    }

    protected override async Task LoadAsync(bool lookAgain)
    {
        if (lookAgain) PcCheck.ExtraApps = null;
        PcCheck.ExtraApps ??= await WorkAsync("Looking at the apps that came with Windows…", ExtraAppsService.Scan);
        ShowItems(PcCheck.ExtraApps, "No unneeded extras found.");
    }

    protected override (string, bool) DescribeAction() => Selected.Count switch
    {
        0 => ("Remove apps", false),
        var count => ($"Remove {Words.Count(count, "app")}", true)
    };

    protected override async Task ActAsync()
    {
        var apps = Selected.Cast<ExtraApp>().ToList();
        if (!ConfirmDialog.Ask($"Remove {Words.Count(apps.Count, "app")}?",
                $"This removes {Words.List(apps.Select(app => app.Name).ToList(), show: 10)} from your account on this PC, along with anything saved inside {(apps.Count == 1 ? "that app" : "those apps")}.",
                "Remove"))
        {
            return;
        }

        var failed = await WorkAsync("Removing… please keep this window open.", () => ExtraAppsService.Remove(apps), isChangingThings: true);

        var removed = apps.Count - failed.Count;
        ShowBanner((removed > 0 ? $"{Words.Count(removed, "app")} removed. " : "")
            + (failed.Count > 0 ? $"Windows didn't let us remove {Words.List(failed.Select(app => app.Name).ToList())}." : ""));

        await LoadAsync(lookAgain: true);
    }
}
