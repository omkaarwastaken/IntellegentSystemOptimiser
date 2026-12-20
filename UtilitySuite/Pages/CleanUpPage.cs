using UtilitySuite.Services;

namespace UtilitySuite.Pages;

public sealed class CleanUpPage : ChoicePage
{
    private CleanUpScan? _scan;
    private LeftoversCard? _leftovers;

    public CleanUpPage(Pc pc) : base(pc)
    {
        Intro.Text = "We only look in temporary files and the Downloads folder. Windows, apps, documents and photos are never touched.";
        ListHeading.Text = pc.IsThisPc ? "From your Downloads" : "From Downloads";
        ListNote.Text = $"Tick anything {(pc.IsThisPc ? "you don't need" : "nobody needs")} any more. It goes to the Recycle Bin{(pc.IsThisPc ? "" : " on that PC")}, so you can still get it back.";
    }

    private List<PersonalFile> SelectedFiles => Selected.Cast<PersonalFile>().ToList();

    private bool IncludeLeftovers => _leftovers?.IsIncluded == true;

    protected override async Task LoadAsync(bool lookAgain)
    {
        if (lookAgain) Pc.Results.CleanUp = null;
        Pc.Results.CleanUp ??= await WorkAsync("Looking for files that aren't needed…", Pc.ScanCleanUpAsync);
        Pc.Refreshed(Area.CleanUp);
        Display(Pc.Results.CleanUp);
    }

    protected override (string, bool) DescribeAction()
    {
        var bytes = (IncludeLeftovers ? _scan!.LeftoverBytes : 0) + SelectedFiles.Sum(file => file.Size);
        var enabled = IncludeLeftovers || Selected.Count > 0;
        return (enabled ? $"Clean up {Words.Size(bytes)}" : "Clean up", enabled);
    }

    protected override async Task ActAsync()
    {
        var scan = _scan!;
        var leftovers = IncludeLeftovers;
        var files = SelectedFiles;

        var plan = new List<string>();
        if (leftovers) plan.Add($"•  {Words.Count(scan.LeftoverPaths.Count, "leftover item")} will be deleted.");
        if (files.Count > 0) plan.Add($"•  {Words.Count(files.Count, "item")} from Downloads will move to the Recycle Bin.");

        if (!ConfirmDialog.Ask("Clean up now?", string.Join("\n", plan) + "\n\nAnything that's being used right now will be left alone.", "Clean up", pc: Pc)) return;

        var report = await WorkAsync("Cleaning up… please keep this window open.", () => Pc.CleanUpAsync(scan, leftovers, files), isChangingThings: true);

        var summary = new List<string>();
        if (report.Deleted > 0) summary.Add($"Done! You freed {Words.Size(report.BytesFreed)}.");
        if (report.Recycled > 0) summary.Add($"{Words.Count(report.Recycled, "item")} moved to the Recycle Bin. Empty it{(Pc.IsThisPc ? "" : " on that PC")} to free another {Words.Size(report.BytesRecycled)}.");
        if (report.LeftAlone > 0) summary.Add($"{Words.Count(report.LeftAlone, "item was", "items were")} in use or protected, so we left {(report.LeftAlone == 1 ? "it" : "them")} alone.");

        if (report.Recycled > 0 && Pc.IsThisPc) ShowResult(string.Join(" ", summary), "Open Recycle Bin", WindowsPages.OpenRecycleBin);
        else ShowResult(string.Join(" ", summary));

        await LoadAsync(lookAgain: true);
    }

    private void Display(CleanUpScan scan)
    {
        _scan = scan;
        _leftovers = scan.LeftoverPaths.Count > 0 ? new LeftoversCard(scan, UpdateAction) : null;
        Extra.Content = _leftovers;

        Show(ListHeading, scan.PersonalFiles.Count > 0);
        Show(ListNote, scan.PersonalFiles.Count > 0);
        ShowItems(scan.PersonalFiles, "Already tidy. There's nothing to clean up.");
    }
}
