namespace Unclutter.Core.Abstractions;

/// <summary>What a shortcut (.lnk) points to.</summary>
/// <param name="TargetPath">The target file or folder, when the shortcut has one.</param>
/// <param name="ProductCode">The Windows Installer product code, for advertised shortcuts created by MSI packages.</param>
public sealed record ShortcutTarget(string? TargetPath, string? ProductCode);

/// <summary>
/// Reads Windows shortcut files.
/// </summary>
public interface IShortcutResolver
{
    /// <summary>Returns what the shortcut points to, or null when it cannot be read.</summary>
    ShortcutTarget? Resolve(string shortcutPath);
}
