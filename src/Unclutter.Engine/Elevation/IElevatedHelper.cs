using System.Security.Principal;
using Unclutter.Core.Apps;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Core.Uninstall;

namespace Unclutter.Engine.Elevation;

/// <summary>
/// The elevated helper, seen from the app's window. It starts the helper the first time it is needed, which shows
/// the Windows UAC prompt.
/// </summary>
public interface IElevatedHelper
{
    /// <exception cref="ElevationDeclinedException">The user did not give administrator permission.</exception>
    Task<UninstallResult> UninstallAsync(InstalledApp app, bool withWindow, CancellationToken cancellationToken);

    /// <exception cref="ElevationDeclinedException">The user did not give administrator permission.</exception>
    Task<CleanupResult> CleanAsync(IReadOnlyList<LeftoverItem> items, CancellationToken cancellationToken);
}

/// <summary>The user said no in the UAC prompt.</summary>
public sealed class ElevationDeclinedException() : Exception("Administrator permission was not given.");

/// <summary>Whether this process has administrator rights, and the profile folder of its user.</summary>
public sealed record ElevationContext(bool IsElevated, string UserProfile)
{
    public static ElevationContext Current()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new ElevationContext(
            new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }
}
