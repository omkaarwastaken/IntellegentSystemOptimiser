using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public sealed class CleanUpPage : ChoicePage
{
    private CleanUpScan? _scan;
    private LeftoversCard? _leftovers;

    public CleanUpPage()
    {
        Intro.Text = "We only look in your temporary files and your Downloads folder. Windows, your apps, and your documents and photos are never touched.";
        ListHeading.Text = "From your Downloads";
        ListNote.Text = "Tick anything you don't need any more. It goes to the Recycle Bin, so you can still get it back.";
    }

    private List<PersonalFile> SelectedFiles => Selected.Cast<PersonalFile>().ToList();

    private bool IncludeLeftovers => _leftovers?.IsIncluded == true;

    protected override async Task LoadAsync(bool lookAgain)
    {
        if (lookAgain) PcCheck.CleanUp = null;
        Display(PcCheck.CleanUp ??= await WorkAsync("Looking for files you don't need…", CleanUpService.Scan));
    }

    protected override (string, bool) DescribeAction()
    {
        var bytes = (IncludeLeftovers ? _scan!.LeftoverBytes : 0) + SelectedFiles.Sum(file => file.Size);
        var enabled = IncludeLeftovers || Selected.Count > 0;
        return (enabled ? $"Clean up {Words.Size(bytes)}" : "Clean up", enabled);
    }

    protected override async Task ActAsync()
    {
        var leftovers = IncludeLeftovers ? _scan!.LeftoverPaths : [];
        var files = SelectedFiles;

        var plan = new List<string>();
        if (leftovers.Count > 0) plan.Add($"•  {Words.Count(leftovers.Count, "leftover item")} will be deleted.");
        if (files.Count > 0) plan.Add($"•  {Words.Count(files.Count, "item")} from your Downloads will move to the Recycle Bin.");

        if (!ConfirmDialog.Ask("Clean up now?", string.Join("\n", plan) + "\n\nAnything that's being used right now will be left alone.", "Clean up")) return;

        var report = await WorkAsync("Cleaning up… please keep this window open.", () => CleanUpService.CleanUp(leftovers, files), isChangingThings: true);

        var summary = new List<string>();
        if (report.DeletedCount > 0) summary.Add($"Done! You freed {Words.Size(report.BytesFreed)}.");
        if (report.RecycledCount > 0) summary.Add($"{Words.Count(report.RecycledCount, "item")} moved to the Recycle Bin. Empty it to free another {Words.Size(report.BytesRecycled)}.");

        var leftAlone = report.SkippedCount + report.FailedCount;
        if (leftAlone > 0) summary.Add($"{Words.Count(leftAlone, "item was", "items were")} in use or protected, so we left {(leftAlone == 1 ? "it" : "them")} alone.");

        if (report.RecycledCount > 0) ShowBanner(string.Join(" ", summary), "Open Recycle Bin", WindowsPages.OpenRecycleBin);
        else ShowBanner(string.Join(" ", summary));

        await LoadAsync(lookAgain: true);
    }

    private void Display(CleanUpScan scan)
    {
        _scan = scan;
        _leftovers = scan.LeftoverPaths.Count > 0 ? new LeftoversCard(scan, UpdateAction) : null;
        Extra.Content = _leftovers;

        Show(ListHeading, scan.PersonalFiles.Count > 0);
        Show(ListNote, scan.PersonalFiles.Count > 0);
        ShowItems(scan.PersonalFiles, "Your PC is already tidy. There's nothing to clean up.");
    }
}
