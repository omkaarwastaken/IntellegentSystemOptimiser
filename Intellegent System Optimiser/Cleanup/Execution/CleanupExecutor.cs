using System;
using System.Collections.Generic;
using System.IO;
using IntellegentSystemOptimiser.Cleanup.Models;
using IntellegentSystemOptimiser.Cleanup.Validation;
using IntellegentSystemOptimiser.Common;
using IntellegentSystemOptimiser.Enumerators;
using UtilitySuite.Shared.Safety;

namespace IntellegentSystemOptimiser.Cleanup.Execution
{
    // Removes files and folders the user has agreed to. Only leftovers in the temporary folder are deleted for
    // good; anything from a personal folder goes to the Recycle Bin. That rule lives here, not in the screens,
    // so nothing that uses this class can get it wrong.
    public class CleanupExecutor : ICleanupExecutor
    {
        private readonly ICleanupSafetyValidator _validator;

        public CleanupExecutor(ICleanupSafetyValidator validator)
        {
            _validator = validator;
        }

        public CleanupReport Execute(IEnumerable<string> paths)
        {
            var report = new CleanupReport();

            foreach (var path in paths)
            {
                var result = new CleanupItemResult { Path = path };
                report.Items.Add(result);

                try
                {
                    Remove(path, result);
                }
                catch (Exception ex)
                {
                    result.Disposition = CleanupDisposition.Failed;
                    result.Error = ex;
                    result.Message = ex.Message;
                }
            }

            return report;
        }

        private void Remove(string path, CleanupItemResult result)
        {
            result.SafetyDecision = _validator.Validate(path);
            if (result.SafetyDecision != CleanupSafetyDecision.Approved)
            {
                Skip(result, $"Skipped: {result.SafetyDecision}");
                return;
            }

            var isFolder = Directory.Exists(path);
            if (isFolder)
            {
                if (!EmptyFolderEnumerator.IsFullyEmpty(new DirectoryInfo(path)))
                {
                    Skip(result, "Skipped: folder is no longer empty.");
                    return;
                }
            }
            else
            {
                // In use now means needed now. It will still be there next time.
                if (IsFileInUse(path))
                {
                    result.SafetyDecision = CleanupSafetyDecision.BlockedOpenHandle;
                    Skip(result, "Skipped: in use by another program.");
                    return;
                }

                result.Size = new FileInfo(path).Length;
            }

            if (!CleanupFolders.IsTemporary(path))
            {
                RecycleBin.Send(path);
                result.Disposition = CleanupDisposition.Recycled;
                result.Message = "Moved to the Recycle Bin.";
                return;
            }

            if (isFolder) DeleteEmptyFolder(path);
            else File.Delete(path);

            result.Disposition = CleanupDisposition.Deleted;
            result.Message = "Deleted.";
        }

        private static void Skip(CleanupItemResult result, string message)
        {
            result.Disposition = CleanupDisposition.Skipped;
            result.Message = message;
        }

        // Deliberately never a "delete everything inside" call: Windows itself refuses to remove a folder that
        // has anything in it, so even a file created a moment ago can't be lost.
        private static void DeleteEmptyFolder(string folder)
        {
            foreach (var subfolder in Directory.GetDirectories(folder))
            {
                DeleteEmptyFolder(subfolder);
            }

            Directory.Delete(folder, recursive: false);
        }

        private static bool IsFileInUse(string path)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                return false;
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }
    }
}