using Unclutter.Core;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Uninstall;

namespace Unclutter.Engine.Elevation;

/// <summary>
/// Runs uninstallers of apps installed for all users in the elevated helper, and everything else in this process.
/// </summary>
public sealed class ElevatingUninstallRunner(
    UninstallRunner local,
    IElevatedHelper helper,
    ElevationContext elevation,
    UnclutterOptions options) : IUninstallRunner
{
    public UninstallCommand? GetCommand(InstalledApp app, bool withWindow = false) => local.GetCommand(app, withWindow);

    public async Task<UninstallResult> RunAsync(InstalledApp app, CancellationToken cancellationToken, bool withWindow = false)
    {
        if (elevation.IsElevated || options.DryRun || app.Kind != AppKind.Desktop || app.Scope != AppScope.Machine)
        {
            return await local.RunAsync(app, cancellationToken, withWindow);
        }

        if (app.IsProtected || AppProtection.IsProtected(app, options.ProtectedApps))
        {
            throw new InvalidOperationException($"{app.DisplayName} is protected and is never uninstalled.");
        }

        try
        {
            return await helper.UninstallAsync(app, withWindow, cancellationToken);
        }
        catch (ElevationDeclinedException)
        {
            return new UninstallResult(UninstallOutcome.ElevationDeclined, local.GetCommand(app, withWindow));
        }
    }
}
