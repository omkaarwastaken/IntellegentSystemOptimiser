using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using IntellegentSystemOptimiser.Cleanup.Models;
using IntellegentSystemOptimiser.Common;
using UtilitySuite.Shared.ProcessSafety;

namespace IntellegentSystemOptimiser.Cleanup.Validation
{
    // Decides whether one file or folder may be removed. Everything is refused unless it passes every check,
    // and it's asked twice: once so that only safe items are ever shown, and again just before removal.
    public class CleanupSafetyValidator : ICleanupSafetyValidator
    {
        private static readonly string[] ProtectedFolders = new[]
            {
                Environment.SpecialFolder.Windows,
                Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.CommonApplicationData,
                Environment.SpecialFolder.ApplicationData,
                Environment.SpecialFolder.LocalApplicationData
            }
            .Select(Environment.GetFolderPath)
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData"))
            .Where(folder => folder.Length > 0)
            .ToArray();

        // Protected at the top of *any* drive, so a second Windows installation is covered as well.
        private static readonly HashSet<string> ProtectedTopLevelNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "Windows", "Windows.old", "Program Files", "Program Files (x86)", "ProgramData", "WindowsApps",
            "Boot", "EFI", "Recovery", "System Volume Information", "$Recycle.Bin", "$WinREAgent", "$SysReset"
        };

        private readonly List<string> _allowedRoots;
        private readonly HashSet<string> _foldersInUse;

        public CleanupSafetyValidator(IEnumerable<string> allowedRoots)
        {
            _allowedRoots = allowedRoots
                .Where(root => !string.IsNullOrWhiteSpace(root))
                .Select(TryNormalize)
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(IsAcceptableRoot)
                .ToList();

            _foldersInUse = FindFoldersInUse(_allowedRoots);
        }

        public CleanupSafetyDecision Validate(string path)
        {
            var fullPath = string.IsNullOrWhiteSpace(path) ? null : TryNormalize(path);
            if (fullPath == null) return CleanupSafetyDecision.BlockedInvalidTarget;

            // "Inside" means strictly inside - the Temp and Downloads folders themselves are never removable.
            var root = _allowedRoots.FirstOrDefault(allowed => IsInside(fullPath, allowed));
            if (root == null) return CleanupSafetyDecision.BlockedOutsideScope;

            if (IsProtected(fullPath)) return CleanupSafetyDecision.BlockedProtectedPath;

            try
            {
                if (!File.Exists(fullPath) && !Directory.Exists(fullPath)) return CleanupSafetyDecision.BlockedMissing;

                if ((File.GetAttributes(fullPath) & FileAttributes.System) != 0)
                {
                    return CleanupSafetyDecision.BlockedProtectedPath;
                }
            }
            catch
            {
                return CleanupSafetyDecision.BlockedProtectedPath;
            }

            if (!RealPath.IsGenuine(fullPath)) return CleanupSafetyDecision.BlockedReparsePoint;

            if (_foldersInUse.Any(folder => IsSameOrInside(fullPath, folder))) return CleanupSafetyDecision.BlockedOpenHandle;

            return CleanupSafetyDecision.Approved;
        }

        // Extra folders come from a text file, so a typo like "C:\" must not open up the whole PC.
        private static bool IsAcceptableRoot(string root)
        {
            if (string.Equals(Path.GetPathRoot(root)?.TrimEnd(Path.DirectorySeparatorChar), root, StringComparison.OrdinalIgnoreCase)) return false;
            if (!Directory.Exists(root) || !RealPath.IsGenuine(root)) return false;
            if (string.Equals(root, CleanupFolders.Temp, StringComparison.OrdinalIgnoreCase)) return true;

            return !IsProtected(root) && !ProtectedFolders.Any(folder => IsInside(folder, root));
        }

        private static bool IsProtected(string fullPath)
        {
            // Temp lives inside AppData, which is otherwise entirely off limits.
            if (IsInside(fullPath, CleanupFolders.Temp)) return false;

            if (ProtectedFolders.Any(folder => IsSameOrInside(fullPath, folder))) return true;

            var relative = fullPath[(Path.GetPathRoot(fullPath)?.Length ?? 0)..];
            return ProtectedTopLevelNames.Contains(relative.Split(Path.DirectorySeparatorChar)[0]);
        }

        // Some programs unpack themselves into Temp and run from there. Their files can look old and unlocked
        // while the program still needs them, so the whole folder is left alone while it's running.
        private static HashSet<string> FindFoldersInUse(List<string> roots)
        {
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    var programPath = ProcessQuery.GetPath(process.Id);
                    var root = programPath == null ? null : roots.FirstOrDefault(r => IsInside(programPath, r));
                    if (root == null) continue;

                    var firstSegment = programPath![(root.Length + 1)..].Split(Path.DirectorySeparatorChar)[0];
                    folders.Add(Path.Combine(root, firstSegment));
                }
            }

            return folders;
        }

        private static bool IsSameOrInside(string path, string folder) =>
            string.Equals(path, folder, StringComparison.OrdinalIgnoreCase) || IsInside(path, folder);

        private static bool IsInside(string path, string folder) =>
            path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private static string? TryNormalize(string path)
        {
            try
            {
                return Path.IsPathFullyQualified(path)
                    ? Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar)
                    : null;
            }
            catch
            {
                return null;
            }
        }
    }
}