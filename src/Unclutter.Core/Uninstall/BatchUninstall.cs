using Unclutter.Core.Apps;

namespace Unclutter.Core.Uninstall;

/// <summary>Where one app of a batch uninstall stands.</summary>
public enum BatchStatus
{
    Waiting,
    Running,

    /// <summary>The uninstaller ran; <see cref="BatchUpdate.Result"/> says how it ended.</summary>
    Finished,

    /// <summary>Protected apps are never uninstalled.</summary>
    Protected,

    /// <summary>Not started: the user stopped the batch or did not close the app.</summary>
    Skipped,
}

/// <summary>A change in one app's status during a batch uninstall.</summary>
public sealed record BatchUpdate(InstalledApp App, BatchStatus Status, UninstallResult? Result = null);
