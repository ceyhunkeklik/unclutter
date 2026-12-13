using Unclutter.Core;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Engine.Cleanup;

namespace Unclutter.Engine.Elevation;

/// <summary>
/// Removes leftovers in the user's profile and HKEY_CURRENT_USER in this process, and sends the rest to the elevated
/// helper. Both apply the same cleanup rules.
/// </summary>
public sealed class ElevatingCleanupService(
    CleanupService local,
    IElevatedHelper helper,
    ElevationContext elevation,
    UnclutterOptions options) : ICleanupService
{
    public CleanupResult Clean(IReadOnlyList<LeftoverItem> items, CancellationToken cancellationToken)
    {
        if (elevation.IsElevated || options.DryRun)
        {
            return local.Clean(items, cancellationToken);
        }

        var elevated = items.Where(item => HelperRequestHandler.NeedsElevation(item, elevation.UserProfile)).ToList();
        var own = local.Clean([.. items.Except(elevated)], cancellationToken);
        if (elevated.Count == 0)
        {
            return own;
        }

        CleanupResult other;
        try
        {
            // Called on a worker thread, so waiting here does not block the window.
            other = helper.CleanAsync(elevated, cancellationToken).GetAwaiter().GetResult();
        }
        catch (ElevationDeclinedException)
        {
            other = Failed(elevated, CleanupFailure.ElevationDeclined, null);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
        {
            other = Failed(elevated, CleanupFailure.Other, ex.Message);
        }

        return own with
        {
            Removed = [.. own.Removed, .. other.Removed],
            Failed = [.. own.Failed, .. other.Failed],
            BackupFolder = own.BackupFolder ?? other.BackupFolder,
        };
    }

    private CleanupResult Failed(List<LeftoverItem> items, CleanupFailure reason, string? detail) =>
        new([], [.. items.Select(item => new FailedLeftover(item, reason, detail))], null, DryRun: false) { Recycled = options.UseRecycleBin };
}
