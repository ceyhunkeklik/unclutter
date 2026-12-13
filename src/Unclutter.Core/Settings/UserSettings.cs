namespace Unclutter.Core.Settings;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>
/// The settings the user can change. Safety settings default to the safe choice, also when they are missing
/// from a saved file.
/// </summary>
public sealed record UserSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;

    /// <summary>
    /// The language of the app as a tag from <see cref="Localization.AppLanguages.Supported"/>, or empty to follow the
    /// Windows display language.
    /// </summary>
    public string Language { get; init; } = string.Empty;

    /// <summary>When on, uninstallers are not started and nothing is removed.</summary>
    public bool DryRun { get; init; }

    /// <summary>When on, removed files and folders go to the Recycle Bin; when off they are deleted for good.</summary>
    public bool UseRecycleBin { get; init; } = true;

    /// <summary>When on, registry keys are exported to .reg files before they are removed.</summary>
    public bool BackUpRegistry { get; init; } = true;

    /// <summary>
    /// When on, uninstallers run quietly when Unclutter knows how. On by default, also when it is missing from a saved
    /// file; a quiet uninstall that does not remove the app can be tried again with the uninstaller's window.
    /// </summary>
    public bool QuietUninstall { get; init; } = true;

    /// <summary>
    /// When on, Unclutter asks GitHub at start whether a newer release exists. On by default; nothing is downloaded or
    /// installed without the user's confirmation.
    /// </summary>
    public bool CheckForUpdates { get; init; } = true;

    /// <summary>Whether the first-run tour is still to be shown. It is turned off when the user finishes or skips the tour.</summary>
    public bool ShowFirstRunHint { get; init; } = true;

    /// <summary>Apps the user protected, by part of their name. Built-in protection rules are not listed here.</summary>
    public IReadOnlyList<string> ProtectedApps { get; init; } = [];

    /// <summary>Adds a protected name. Blank names and names already in the list are ignored.</summary>
    public UserSettings WithProtectedApp(string name)
    {
        name = name.Trim();
        return name.Length == 0 || ProtectedApps.Contains(name, StringComparer.OrdinalIgnoreCase)
            ? this
            : this with { ProtectedApps = [.. ProtectedApps, name] };
    }

    public UserSettings WithoutProtectedApp(string name) =>
        this with { ProtectedApps = [.. ProtectedApps.Where(entry => !entry.Equals(name, StringComparison.OrdinalIgnoreCase))] };

    /// <summary>Copies the settings the engine uses into its options.</summary>
    public void ApplyTo(UnclutterOptions options)
    {
        options.DryRun = DryRun;
        options.UseRecycleBin = UseRecycleBin;
        options.BackUpRegistry = BackUpRegistry;
        options.QuietUninstall = QuietUninstall;
        options.ProtectedApps = ProtectedApps;
    }
}
