using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Elevation;

/// <summary>
/// Does the work the elevated helper is asked for, and refuses anything else. It never runs a command or removes a
/// path just because it was sent: it reads the installed apps itself and applies the safety rules again.
/// </summary>
/// <param name="desktopApps">The apps in the registry's uninstall lists, read by the helper itself.</param>
/// <param name="userProfile">The profile folder of the user whose window sent the requests.</param>
public sealed class HelperRequestHandler(
    IAppInventory desktopApps,
    IUninstallRunner runner,
    ICleanupService cleanup,
    UnclutterOptions options,
    string userProfile)
{
    /// <summary>
    /// Runs the uninstaller of an app installed for all users. Apps installed for one user are refused: any program
    /// of that user can change their uninstall entry, so running it elevated would lift that program's rights.
    /// </summary>
    /// <exception cref="HelperRefusedException">The app is not installed for all users, or is protected.</exception>
    public Task<UninstallResult> UninstallAsync(UninstallRequest request, CancellationToken cancellationToken)
    {
        request.Settings.ApplyTo(options);
        var app = desktopApps.GetInstalledApps().FirstOrDefault(candidate => candidate.Id == request.AppId)
            ?? throw new HelperRefusedException($"{request.AppId} is not installed.");
        if (app.Kind != AppKind.Desktop || app.Scope != AppScope.Machine)
        {
            throw new HelperRefusedException($"{app.Id} is not installed for all users.");
        }

        if (app.IsProtected)
        {
            throw new HelperRefusedException($"{app.Id} is protected.");
        }

        return runner.RunAsync(app, cancellationToken, request.WithWindow);
    }

    /// <summary>
    /// Removes the items that need administrator rights and that no installed app uses. Every other item is
    /// reported as protected and left alone.
    /// </summary>
    public CleanupResult Clean(CleanRequest request, CancellationToken cancellationToken)
    {
        request.Settings.ApplyTo(options);
        var installed = desktopApps.GetInstalledApps();
        var folders = installed.SelectMany(AppFolders.KnownFolders).ToList();
        var entries = installed
            .Where(app => app.Scope == AppScope.Machine)
            .Select(app => $@"{RegistryAppInventory.UninstallKeyPath}\{app.KeyName}")
            .ToList();

        var allowed = new List<LeftoverItem>();
        var refused = new List<FailedLeftover>();
        foreach (var item in request.Items)
        {
            if (Allows(item, folders, entries))
            {
                allowed.Add(item);
            }
            else
            {
                refused.Add(new FailedLeftover(item, CleanupFailure.Protected));
            }
        }

        var result = cleanup.Clean(allowed, cancellationToken);
        return result with { Failed = [.. result.Failed, .. refused] };
    }

    /// <summary>
    /// True for what only an administrator can remove: keys under HKEY_LOCAL_MACHINE, and files and folders outside
    /// the user's profile. Everything else is removed by the window itself, with the user's own rights.
    /// </summary>
    public static bool NeedsElevation(LeftoverItem item, string userProfile) =>
        item.RegistryKey is { } key
            ? key.Root == RegistryRoot.LocalMachine
            : !PathUtil.IsSameOrUnder(item.Path, userProfile);

    private bool Allows(LeftoverItem item, List<string> folders, List<string> entries)
    {
        if (!NeedsElevation(item, userProfile))
        {
            return false;
        }

        if (item.Kind == LeftoverKind.RegistryKey)
        {
            return item.RegistryKey is { } key && !entries.Exists(entry => entry.Equals(key.Path.Trim('\\'), StringComparison.OrdinalIgnoreCase));
        }

        return item.RegistryKey is null &&
            Path.IsPathFullyQualified(item.Path) && !item.Path.StartsWith(@"\\", StringComparison.Ordinal) &&
            !folders.Exists(folder => PathUtil.IsSameOrUnder(item.Path, folder) || PathUtil.IsSameOrUnder(folder, item.Path));
    }
}

/// <summary>The helper refused a request that it must never do.</summary>
public sealed class HelperRefusedException(string message) : Exception(message);
