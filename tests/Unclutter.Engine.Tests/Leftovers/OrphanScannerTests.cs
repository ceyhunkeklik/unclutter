using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Leftovers;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Leftovers;
using Unclutter.Engine.Tests.Fakes;

namespace Unclutter.Engine.Tests.Leftovers;

public class OrphanScannerTests
{
    private const string Roaming = @"X:\Users\Test\AppData\Roaming";
    private const string Local = @"X:\Users\Test\AppData\Local";
    private const string ProgramFiles = @"X:\Program Files";
    private const string StartMenu = @"X:\Users\Test\Start Menu\Programs";
    private const string Desktop = @"X:\Users\Test\Desktop";

    private readonly InMemoryFileSystem _files = new();
    private readonly InMemoryRegistry _registry = new();
    private readonly FakeShortcutResolver _shortcuts = new();
    private readonly FakePackageManager _packages = new();

    private static readonly InstalledApp Paint = new()
    {
        Id = "HKLM64\\ContosoPaint",
        KeyName = "ContosoPaint",
        DisplayName = "Contoso Paint 3.0",
        Publisher = "Contoso Ltd.",
        InstallLocation = $@"{ProgramFiles}\Contoso\Paint",
        UninstallString = $@"""{ProgramFiles}\Contoso\Paint\uninstall.exe""",
        Is64Bit = true,
        Scope = AppScope.Machine,
    };

    public OrphanScannerTests() =>
        _files.AddFile($@"{ProgramFiles}\Contoso\Paint\uninstall.exe", 10)
            .AddDirectory(Roaming)
            .AddDirectory(Local)
            .AddDirectory(StartMenu)
            .AddDirectory(Desktop);

    private IReadOnlyList<LeftoverItem> Scan(params InstalledApp[] apps) =>
        new OrphanScanner(
                _files,
                _registry,
                _shortcuts,
                _packages,
                new ScanLocations([Roaming, Local, ProgramFiles], [StartMenu], [Desktop], $@"{Local}\Packages")
                {
                    ProgramFolders = [ProgramFiles],
                })
            .Scan(apps.Length == 0 ? [Paint] : apps, TestContext.Current.CancellationToken);

    private static IEnumerable<(string Path, LeftoverConfidence Confidence, LeftoverReason Reason)> Summary(IEnumerable<LeftoverItem> items) =>
        items.Select(item => (item.Path, item.Confidence, item.Reason));

    [Fact]
    public void Offers_empty_folders_that_no_installed_app_uses()
    {
        _files.AddDirectory($@"{Roaming}\Fabrikam Notes")
            .AddDirectory($@"{ProgramFiles}\Old Tool")
            .AddFile($@"{Roaming}\Northwind\settings.json", 5)
            .AddDirectory($@"{Roaming}\Contoso Paint")
            .AddDirectory($@"{Roaming}\Microsoft Edge Helper");

        Summary(Scan()).Should().BeEquivalentTo([
            ($@"{ProgramFiles}\Old Tool", LeftoverConfidence.Medium, LeftoverReason.EmptyFolder),
            ($@"{Roaming}\Fabrikam Notes", LeftoverConfidence.Low, LeftoverReason.EmptyFolder),
        ]);
    }

    [Fact]
    public void Offers_program_files_folders_without_programs_or_owner()
    {
        _files.AddFile($@"{ProgramFiles}\Old Tool\logs\today.log", 300)
            .AddFile($@"{ProgramFiles}\Portable Tool\bin\tool.exe", 1000)
            .AddFile($@"{ProgramFiles}\Contoso Labs\notes.txt", 10);

        Scan().Should().ContainSingle().Which.Should().Be(
            new LeftoverItem(LeftoverKind.Folder, $@"{ProgramFiles}\Old Tool", LeftoverConfidence.Medium, LeftoverReason.NoOwner)
            {
                SizeBytes = 300,
            });
    }

    [Fact]
    public void Never_offers_a_folder_that_holds_an_installed_app()
    {
        var viewer = Paint with { Id = "viewer", KeyName = "viewer", DisplayName = "Viewer", Publisher = null, InstallLocation = $@"{ProgramFiles}\Tools\Viewer" };
        _files.AddFile($@"{ProgramFiles}\Tools\Viewer\readme.txt", 10);

        Scan(Paint, viewer).Should().BeEmpty();
    }

    [Fact]
    public void Offers_shortcuts_whose_target_is_gone_and_empty_start_menu_folders()
    {
        _files.AddFile($@"{Desktop}\Old Tool.lnk", 2)
            .AddFile($@"{Desktop}\Offline.lnk", 2)
            .AddFile($@"{Desktop}\Share.lnk", 2)
            .AddFile($@"{StartMenu}\Contoso\Paint.lnk", 2)
            .AddDirectory($@"{StartMenu}\Old Tool")
            .AddDirectory($@"{StartMenu}\Startup");
        _shortcuts.Add($@"{Desktop}\Old Tool.lnk", @"X:\Program Files\Old Tool\tool.exe")
            .Add($@"{Desktop}\Offline.lnk", @"Q:\Tools\tool.exe")
            .Add($@"{Desktop}\Share.lnk", @"\\server\tools\tool.exe")
            .Add($@"{StartMenu}\Contoso\Paint.lnk", $@"{ProgramFiles}\Contoso\Paint\uninstall.exe");

        Summary(Scan()).Should().BeEquivalentTo([
            ($@"{Desktop}\Old Tool.lnk", LeftoverConfidence.Medium, LeftoverReason.MissingTarget),
            ($@"{StartMenu}\Old Tool", LeftoverConfidence.Medium, LeftoverReason.EmptyFolder),
        ]);
    }

    [Fact]
    public void Offers_empty_registry_keys_that_no_installed_app_uses()
    {
        _registry.Set(RegistryRoot.CurrentUser, RegistryBitness.Bit64, @"Software\Old Tool")
            .Set(RegistryRoot.CurrentUser, RegistryBitness.Bit64, @"Software\Northwind", ("Theme", "dark"))
            .Set(RegistryRoot.CurrentUser, RegistryBitness.Bit64, @"Software\Contoso")
            .Set(RegistryRoot.CurrentUser, RegistryBitness.Bit64, @"Software\Microsoft");

        Summary(Scan()).Should().Equal((@"HKEY_CURRENT_USER\Software\Old Tool", LeftoverConfidence.Low, LeftoverReason.EmptyKey));
    }

    [Fact]
    public void Offers_uninstall_entries_whose_uninstaller_and_folder_are_gone()
    {
        var gone = Paint with { Id = "gone", KeyName = "Gone", DisplayName = "Gone Tool", Publisher = null, InstallLocation = @"X:\Gone", UninstallString = @"X:\Gone\uninstall.exe" };
        var offline = gone with { Id = "offline", KeyName = "Offline", DisplayName = "Offline Tool", UninstallString = @"Q:\Tool\uninstall.exe" };
        var msi = gone with { Id = "msi", KeyName = "Msi", DisplayName = "Msi Tool", ProductCode = "{12345678-ABCD-4ABC-8ABC-1234567890AB}" };
        var isProtected = gone with { Id = "protected", KeyName = "Protected", DisplayName = "Protected Tool", IsProtected = true };

        Summary(Scan(Paint, gone, offline, msi, isProtected)).Should().Equal(
            (@"HKEY_LOCAL_MACHINE\Software\Microsoft\Windows\CurrentVersion\Uninstall\Gone", LeftoverConfidence.Medium, LeftoverReason.BrokenUninstallEntry));
    }

    [Fact]
    public void Offers_data_of_app_packages_that_are_no_longer_installed()
    {
        _packages.Add("Contoso.Notes_abc123def4567", "Contoso Notes");
        _files.AddDirectory($@"{Local}\Packages\Contoso.Notes_abc123def4567")
            .AddFile($@"{Local}\Packages\Fabrikam.Reader_xyz789abc0123\LocalState\data.db", 50)
            .AddDirectory($@"{Local}\Packages\Microsoft.Photos_8wekyb3d8bbwe")
            .AddDirectory($@"{Local}\Packages\not a package");

        Summary(Scan()).Should().Equal(
            ($@"{Local}\Packages\Fabrikam.Reader_xyz789abc0123", LeftoverConfidence.Low, LeftoverReason.OrphanedPackageData));
    }
}
