using System.IO;
using IntellegentSystemOptimiser.Cleanup.Execution;
using IntellegentSystemOptimiser.Cleanup.Models;
using IntellegentSystemOptimiser.Cleanup.Validation;
using IntellegentSystemOptimiser.Common;
using IntellegentSystemOptimiser.Enumerators;

namespace UtilitySuite.Services;

public sealed class PersonalFile : Choice
{
    public required string FilePath { get; init; }
    public long Size { get; init; }

    // Set when this is an extra copy: the copy that stays.
    public string? KeptCopy { get; init; }
}

public sealed record CleanUpScan(
    IReadOnlyList<string> LeftoverPaths,
    long LeftoverBytes,
    IReadOnlyList<PersonalFile> PersonalFiles)
{
    // See Choice.Key.
    public string Key { get; set; } = string.Empty;
}

public sealed record CleanUpResult(int Deleted, long BytesFreed, int Recycled, long BytesRecycled, int LeftAlone);

public static class CleanUpService
{
    public static CleanUpScan Scan()
    {
        // Only things that have already passed every safety check are ever shown.
        var validator = new CleanupSafetyValidator(CleanupFolders.All());
        bool IsSafe(string path) => validator.Validate(path) == CleanupSafetyDecision.Approved;

        var files = JunkFileEnumerator.FindJunkFiles().Where(file => IsSafe(file.Path)).ToList();
        var emptyFolders = EmptyFolderEnumerator.FindEmptyFolders().Where(folder => IsSafe(folder.Path)).ToList();
        var copies = DuplicateFileEnumerator.FindDuplicateFiles().Where(copy => IsSafe(copy.Path)).ToList();

        var leftovers = files.Where(file => file.IsTemporary).ToList();

        // Don't suggest removing a file as "old" when it's the one we're keeping in place of its copies, and
        // don't list the same file twice.
        var alreadyCovered = copies.SelectMany(copy => new[] { copy.Path, copy.OriginalPath })
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var personal = copies.Select(copy => new PersonalFile
            {
                Name = Path.GetFileName(copy.Path),
                Description = $"Exact copy of \"{Path.GetFileName(copy.OriginalPath)}\"",
                Detail = Words.Size(copy.Size),
                FilePath = copy.Path,
                Size = copy.Size,
                KeptCopy = copy.OriginalPath
            })
            .Concat(files.Where(file => !file.IsTemporary && !alreadyCovered.Contains(file.Path)).Select(file => new PersonalFile
            {
                Name = Path.GetFileName(file.Path),
                Description = $"Saved or changed {Words.Ago(file.LastModified)}",
                Detail = Words.Size(file.Size),
                FilePath = file.Path,
                Size = file.Size
            }))
            .OrderByDescending(file => file.Size)
            .Concat(emptyFolders.Where(folder => !folder.IsTemporary).Select(folder => new PersonalFile
            {
                Name = Path.GetFileName(folder.Path),
                Description = "Empty folder",
                FilePath = folder.Path
            }))
            .ToList();

        return new CleanUpScan(
            leftovers.Select(file => file.Path)
                .Concat(emptyFolders.Where(folder => folder.IsTemporary).Select(folder => folder.Path))
                .ToList(),
            leftovers.Sum(file => file.Size),
            personal);
    }

    public static CleanUpResult CleanUp(IEnumerable<string> leftoverPaths, IEnumerable<PersonalFile> personalFiles)
    {
        // Never remove a copy if the one we promised to keep has gone in the meantime.
        var stillSafe = personalFiles.Where(file => file.KeptCopy == null || File.Exists(file.KeptCopy));

        var report = new CleanupExecutor(new CleanupSafetyValidator(CleanupFolders.All()))
            .Execute(leftoverPaths.Concat(stillSafe.Select(file => file.FilePath)));

        return new CleanUpResult(report.DeletedCount, report.BytesFreed, report.RecycledCount, report.BytesRecycled,
            report.SkippedCount + report.FailedCount);
    }
}
