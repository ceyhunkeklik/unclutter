namespace Unclutter.Core.Apps;

/// <summary>How an app is installed.</summary>
public enum AppKind
{
    /// <summary>A classic desktop app, listed in the registry's uninstall keys and removed by its own uninstaller.</summary>
    Desktop,

    /// <summary>A Microsoft Store or other MSIX app package, installed for the current user and removed by Windows.</summary>
    Package,
}
