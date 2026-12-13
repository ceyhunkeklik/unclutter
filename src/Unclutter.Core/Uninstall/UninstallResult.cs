namespace Unclutter.Core.Uninstall;

public enum UninstallOutcome
{
    /// <summary>The uninstaller finished and the app is no longer registered.</summary>
    Removed,

    /// <summary>The uninstaller finished but the app is still registered, for example because it was cancelled.</summary>
    NotRemoved,

    /// <summary>The user stopped waiting. The uninstaller may still be running.</summary>
    Cancelled,

    /// <summary>The uninstaller did not finish in time. It may still be running.</summary>
    TimedOut,

    /// <summary>The uninstaller could not be started.</summary>
    Failed,

    /// <summary>The app has no uninstaller.</summary>
    NoUninstaller,

    /// <summary>Dry run: the uninstaller was not started.</summary>
    DryRun,

    /// <summary>The uninstaller needs administrator permission, and the user did not give it.</summary>
    ElevationDeclined,
}

/// <summary>What happened when an app's uninstaller ran.</summary>
public sealed record UninstallResult(UninstallOutcome Outcome, UninstallCommand? Command = null, int? ExitCode = null)
{
    /// <summary>Windows Installer and many installers report 3010 or 1641 when a restart is needed.</summary>
    public bool RestartRequired => ExitCode is 3010 or 1641;

    /// <summary>Why it failed, when Windows said so; for app packages.</summary>
    public string? Error { get; init; }

    /// <summary>
    /// True when the uninstaller ran quietly but the app is still there, or could not be started quietly: running it
    /// again with its window may work.
    /// </summary>
    public bool CanRetryWithWindow => Command?.Quiet == true && Outcome is UninstallOutcome.NotRemoved or UninstallOutcome.Failed;
}
