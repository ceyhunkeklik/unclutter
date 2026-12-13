namespace Unclutter.Engine.Leftovers;

/// <summary>
/// Where the leftover scanner looks.
/// </summary>
/// <param name="DataFolders">Folders whose subfolders may belong to an app: AppData, ProgramData, Program Files.</param>
/// <param name="StartMenus">Start menu program folders, searched with their subfolders.</param>
/// <param name="Desktops">Desktops, searched without subfolders.</param>
/// <param name="PackageData">The folder that holds the data of the current user's app packages, one subfolder per
/// package family.</param>
public sealed record ScanLocations(
    IReadOnlyList<string> DataFolders,
    IReadOnlyList<string> StartMenus,
    IReadOnlyList<string> Desktops,
    string? PackageData = null)
{
    /// <summary>The Program Files folders among <see cref="DataFolders"/>, where apps keep their programs.</summary>
    public IReadOnlyList<string> ProgramFolders { get; init; } = [];

    public static ScanLocations FromEnvironment()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        var programFolders = Existing(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));

        return new ScanLocations(
            Existing(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                localAppData,
                Path.Combine(localAppData, "Programs"),
                Path.Combine(Path.GetDirectoryName(localAppData) ?? localAppData, "LocalLow"),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)),
            Existing(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)),
            Existing(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)),
            localAppData.Length > 0 ? Path.Combine(localAppData, "Packages") : null)
        {
            ProgramFolders = programFolders,
        };
    }

    private static string[] Existing(params string[] folders) =>
        [.. folders.Where(folder => folder.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)];
}
