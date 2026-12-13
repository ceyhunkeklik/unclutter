using System.Globalization;
using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Cleanup;

/// <summary>
/// Removes the leftovers the user selected, in a way that can be undone.
/// </summary>
/// <remarks>
/// Files and folders are moved to the Recycle Bin. Each registry key is exported to a .reg file in a new
/// backup folder first, and is removed only when the export succeeded. The user can turn off the Recycle Bin
/// and the backup in Settings; the protection checks below apply either way. Shared folders and top-level or
/// system registry keys are refused here again, whatever the scanner said. In dry-run mode nothing changes.
/// </remarks>
public sealed class CleanupService(
    IRecycleBin recycleBin,
    IRegistryWriter registry,
    IFileSystem fileSystem,
    UnclutterOptions options,
    TimeProvider time) : ICleanupService
{
    private static readonly string[] ProtectedKeyPrefixes =
    [
        @"Software\Microsoft\Windows NT",
        @"Software\Classes",
        @"Software\Policies",
        @"Software\WOW6432Node",
        @"System",
    ];

    public CleanupResult Clean(IReadOnlyList<LeftoverItem> items, CancellationToken cancellationToken)
    {
        var removed = new List<LeftoverItem>();
        var failed = new List<FailedLeftover>();
        string? backupFolder = null;
        var backupNumber = 0;
        var useRecycleBin = options.UseRecycleBin;
        var backUpRegistry = options.BackUpRegistry;

        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (IsProtected(item))
            {
                failed.Add(new FailedLeftover(item, CleanupFailure.Protected));
                continue;
            }

            if (options.DryRun)
            {
                removed.Add(item);
                continue;
            }

            try
            {
                if (item.RegistryKey is { } key)
                {
                    // Removing a parent key also removes its subkeys, so a key can already be gone when its turn comes.
                    if (!registry.KeyExists(key))
                    {
                        removed.Add(item);
                        continue;
                    }

                    if (backUpRegistry)
                    {
                        backupFolder ??= CreateBackupFolder();
                        var file = Path.Combine(backupFolder, $"{++backupNumber:D3}.reg");
                        try
                        {
                            registry.Export(key, file);
                        }
                        catch (CleanupException ex)
                        {
                            throw new CleanupException(CleanupFailure.BackupFailed, ex.Message, ex);
                        }
                    }

                    registry.DeleteTree(key);
                }
                else if (fileSystem.FileExists(item.Path) || fileSystem.DirectoryExists(item.Path))
                {
                    if (useRecycleBin)
                    {
                        recycleBin.Recycle(item.Path);
                    }
                    else
                    {
                        recycleBin.Delete(item.Path);
                    }
                }

                // An item that is already gone counts as removed.
                removed.Add(item);
            }
            catch (CleanupException ex)
            {
                failed.Add(new FailedLeftover(item, ex.Reason, ex.Message));
            }
        }

        return new CleanupResult(removed, failed, backupFolder, options.DryRun) { Recycled = useRecycleBin };
    }

    private string CreateBackupFolder()
    {
        var name = time.GetLocalNow().ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        var folder = Path.Combine(options.BackupFolder, name);
        for (var attempt = 2; fileSystem.DirectoryExists(folder); attempt++)
        {
            folder = Path.Combine(options.BackupFolder, $"{name}_{attempt}");
        }

        return folder;
    }

    private static bool IsProtected(LeftoverItem item)
    {
        if (item.Kind == LeftoverKind.RegistryKey)
        {
            if (item.RegistryKey is not { } key)
            {
                return true;
            }

            var path = key.Path.Trim('\\');
            var depth = path.Split('\\', StringSplitOptions.RemoveEmptyEntries).Length;
            return depth < 2 ||
                path.Equals(@"Software\Microsoft", StringComparison.OrdinalIgnoreCase) ||
                IsSameOrParentKey(path, RegistryAppInventory.UninstallKeyPath) ||
                Array.Exists(ProtectedKeyPrefixes, prefix =>
                    path.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith(prefix + "\\", StringComparison.OrdinalIgnoreCase));
        }

        return item.RegistryKey is not null || SharedFolders.IsShared(item.Path);
    }

    private static bool IsSameOrParentKey(string key, string other) =>
        other.Equals(key, StringComparison.OrdinalIgnoreCase) ||
        other.StartsWith(key + "\\", StringComparison.OrdinalIgnoreCase);
}
