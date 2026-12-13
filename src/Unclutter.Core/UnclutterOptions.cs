namespace Unclutter.Core;

/// <summary>
/// Settings that change how the engine behaves.
/// </summary>
public sealed class UnclutterOptions
{
    /// <summary>When true, nothing is run, removed or changed; the engine only reports what it would do.</summary>
    public bool DryRun { get; set; }

    /// <summary>When true, removed files and folders go to the Recycle Bin; when false they are deleted for good.</summary>
    public bool UseRecycleBin { get; set; } = true;

    /// <summary>When true, registry keys are exported to .reg files before they are removed.</summary>
    public bool BackUpRegistry { get; set; } = true;

    /// <summary>
    /// When true, uninstallers run quietly when Unclutter knows how: the app's own quiet command, or the silent
    /// switches of Windows Installer, Inno Setup and NSIS uninstallers. Other uninstallers run as usual.
    /// </summary>
    public bool QuietUninstall { get; set; } = true;

    /// <summary>Apps the user protected, by part of their name, on top of the built-in protection rules.</summary>
    public IReadOnlyList<string> ProtectedApps { get; set; } = [];

    /// <summary>How long to wait for an app's uninstaller before giving up.</summary>
    public TimeSpan UninstallTimeout { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>Where registry backups are written, one subfolder per cleanup.</summary>
    public string BackupFolder { get; init; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Unclutter", "Backups");
}
