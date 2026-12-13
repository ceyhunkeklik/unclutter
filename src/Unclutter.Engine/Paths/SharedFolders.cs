namespace Unclutter.Engine.Paths;

/// <summary>
/// Folders that belong to Windows or are shared by many apps. They never identify a single app
/// and are never removed themselves.
/// </summary>
public static class SharedFolders
{
    private static readonly string[] SharedNames =
    [
        "Microsoft",
        "Microsoft Shared",
        "Common Files",
        "WindowsApps",
        "Packages",
        "Programs",
        "Temp",
    ];

    private static readonly Lazy<string[]> KnownRoots = new(() =>
    [
        .. new[]
        {
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.CommonProgramFiles,
            Environment.SpecialFolder.CommonProgramFilesX86,
            Environment.SpecialFolder.CommonApplicationData,
            Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolder.UserProfile,
            Environment.SpecialFolder.Desktop,
            Environment.SpecialFolder.CommonDesktopDirectory,
            Environment.SpecialFolder.StartMenu,
            Environment.SpecialFolder.CommonStartMenu,
            Environment.SpecialFolder.Programs,
            Environment.SpecialFolder.CommonPrograms,
            Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolder.Windows,
        }
        .Select(Environment.GetFolderPath)
        .Select(PathUtil.Normalize)
        .OfType<string>()
        .Where(path => path.Length > 0),
    ]);

    private static string? WindowsFolder => PathUtil.Normalize(Environment.GetFolderPath(Environment.SpecialFolder.Windows));

    /// <summary>True for drive roots, well-known system and profile folders, anything under the Windows folder, and shared folder names.</summary>
    public static bool IsShared(string? path)
    {
        var full = PathUtil.Normalize(path);
        if (full is null)
        {
            return true;
        }

        if (string.Equals(full, Path.GetPathRoot(full), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (WindowsFolder is { } windows && PathUtil.IsSameOrUnder(full, windows))
        {
            return true;
        }

        if (Array.Exists(KnownRoots.Value, root => string.Equals(root, full, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var name = Path.GetFileName(full);
        return Array.Exists(SharedNames, shared => shared.Equals(name, StringComparison.OrdinalIgnoreCase));
    }
}
