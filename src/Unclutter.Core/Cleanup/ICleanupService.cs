using Unclutter.Core.Leftovers;

namespace Unclutter.Core.Cleanup;

/// <summary>
/// Removes leftovers the user selected: files and folders go to the Recycle Bin, and registry keys are
/// backed up as .reg files before they are removed.
/// </summary>
public interface ICleanupService
{
    CleanupResult Clean(IReadOnlyList<LeftoverItem> items, CancellationToken cancellationToken);
}
