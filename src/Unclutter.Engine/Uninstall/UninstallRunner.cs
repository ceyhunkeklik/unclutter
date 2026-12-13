using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;

using Unclutter.Engine.Apps;

namespace Unclutter.Engine.Uninstall;

/// <summary>
/// Runs an app's own uninstaller, waits for it and every process it starts, then checks the uninstall list.
/// App packages have no uninstaller of their own: Windows removes them.
/// </summary>
public sealed class UninstallRunner(
    IProcessRunner processes,
    IPackageManager packages,
    IAppInventory inventory,
    QuietCommandBuilder quietCommands,
    UnclutterOptions options) : IUninstallRunner
{
    /// <summary>
    /// The quiet command when quiet uninstalls are on and Unclutter knows one for the app; otherwise the app's
    /// usual uninstaller.
    /// </summary>
    public UninstallCommand? GetCommand(InstalledApp app, bool withWindow = false) =>
        app.Kind == AppKind.Package ? null
        : !withWindow && options.QuietUninstall && quietCommands.Build(app) is { } quiet ? quiet
        : UninstallCommandBuilder.Build(app);

    public async Task<UninstallResult> RunAsync(InstalledApp app, CancellationToken cancellationToken, bool withWindow = false)
    {
        // Checked again here: the user may have protected the app after it was read.
        if (app.IsProtected || AppProtection.IsProtected(app, options.ProtectedApps))
        {
            throw new InvalidOperationException($"{app.DisplayName} is protected and is never uninstalled.");
        }

        if (app.Kind == AppKind.Package)
        {
            return await RemovePackageAsync(app, cancellationToken);
        }

        var command = GetCommand(app, withWindow);
        if (command is null)
        {
            return new UninstallResult(UninstallOutcome.NoUninstaller);
        }

        if (options.DryRun)
        {
            return new UninstallResult(UninstallOutcome.DryRun, command);
        }

        int exitCode;
        try
        {
            exitCode = await processes.RunAsync(command.FileName, command.Arguments, options.UninstallTimeout, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new UninstallResult(UninstallOutcome.Cancelled, command);
        }
        catch (TimeoutException)
        {
            return new UninstallResult(UninstallOutcome.TimedOut, command);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            return new UninstallResult(UninstallOutcome.Failed, command);
        }

        var stillInstalled = inventory.GetInstalledApps().Any(other => other.Id == app.Id);
        return new UninstallResult(stillInstalled ? UninstallOutcome.NotRemoved : UninstallOutcome.Removed, command, exitCode);
    }

    private async Task<UninstallResult> RemovePackageAsync(InstalledApp app, CancellationToken cancellationToken)
    {
        if (app.PackageFullName is not { Length: > 0 } fullName)
        {
            return new UninstallResult(UninstallOutcome.NoUninstaller);
        }

        if (options.DryRun)
        {
            return new UninstallResult(UninstallOutcome.DryRun);
        }

        PackageRemoval removal;
        try
        {
            removal = await packages.RemoveAsync(fullName, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new UninstallResult(UninstallOutcome.Cancelled);
        }

        if (!removal.Succeeded)
        {
            return new UninstallResult(UninstallOutcome.Failed) { Error = removal.Error };
        }

        var stillInstalled = inventory.GetInstalledApps().Any(other => other.Id == app.Id);
        return new UninstallResult(stillInstalled ? UninstallOutcome.NotRemoved : UninstallOutcome.Removed);
    }
}
