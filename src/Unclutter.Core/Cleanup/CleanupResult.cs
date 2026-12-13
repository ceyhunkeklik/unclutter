using Unclutter.Core.Leftovers;

namespace Unclutter.Core.Cleanup;

public enum CleanupFailure
{
    /// <summary>A file is open in another program.</summary>
    InUse,

    /// <summary>Windows refused access.</summary>
    AccessDenied,

    /// <summary>The registry key could not be backed up, so it was left alone.</summary>
    BackupFailed,

    /// <summary>The item is protected and is never removed.</summary>
    Protected,

    /// <summary>The user cancelled, or something else went wrong.</summary>
    Other,

    /// <summary>Removing the item needs administrator permission, and the user did not give it.</summary>
    ElevationDeclined,
}

/// <summary>An item that could not be removed, and why.</summary>
public sealed record FailedLeftover(LeftoverItem Item, CleanupFailure Reason, string? Detail = null);

/// <summary>What a cleanup did.</summary>
public sealed record CleanupResult(
    IReadOnlyList<LeftoverItem> Removed,
    IReadOnlyList<FailedLeftover> Failed,
    string? BackupFolder,
    bool DryRun)
{
    /// <summary>True when removed files and folders went to the Recycle Bin; false when they were deleted for good.</summary>
    public bool Recycled { get; init; } = true;

    /// <summary>Total size of the removed files and folders.</summary>
    public long RemovedBytes => Removed.Sum(item => item.SizeBytes ?? 0);
}

/// <summary>Thrown by the platform layer when an item cannot be removed or backed up.</summary>
public sealed class CleanupException(CleanupFailure reason, string message, Exception? inner = null) : Exception(message, inner)
{
    public CleanupFailure Reason { get; } = reason;
}
