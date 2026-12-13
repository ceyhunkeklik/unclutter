using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Leftovers;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Leftovers;
using Unclutter.Engine.Tests.Fakes;

namespace Unclutter.Engine.Tests.Leftovers;

public class LeftoverScannerTests
{
    private const string Roaming = @"X:\Users\Test\AppData\Roaming";
    private const string Local = @"X:\Users\Test\AppData\Local";
    private const string ProgramData = @"X:\ProgramData";
    private const string ProgramFiles = @"X:\Program Files";
    private const string StartMenu = @"X:\Users\Test\Start Menu\Programs";
    private const string Desktop = @"X:\Users\Test\Desktop";

    private readonly InMemoryFileSystem _files = new();
    private readonly InMemoryRegistry _registry = new();
    private readonly FakeShortcutResolver _shortcuts = new();

    private static readonly InstalledApp Paint = new()
    {
        Id = "HKLM64\\ContosoPaint",
        KeyName = "ContosoPaint",
        DisplayName = "Contoso Paint 3.0",
        Publisher = "Contoso Ltd.",
        InstallLocation = $@"{ProgramFiles}\Contoso\Paint",
        IconPath = $@"{ProgramFiles}\Contoso\Paint\paint.exe",
        UninstallString = $@"""{ProgramFiles}\Contoso\Paint\uninstall.exe""",
        Is64Bit = true,
        Scope = AppScope.Machine,
    };

    private static readonly InstalledApp Viewer = new()
    {
        Id = "HKLM64\\FabrikamViewer",
        KeyName = "FabrikamViewer",
        DisplayName = "Fabrikam Viewer",
        Publisher = "Fabrikam",
        InstallLocation = $@"{ProgramFiles}\Fabrikam Viewer",
        Is64Bit = true,
        Scope = AppScope.Machine,
    };

    private IReadOnlyList<LeftoverItem> Scan(InstalledApp app, params InstalledApp[] others) =>
        new LeftoverScanner(_files, _registry, _shortcuts, new ScanLocations([Roaming, Local, ProgramData, ProgramFiles], [StartMenu], [Desktop], $@"{Local}\Packages"))
            .Scan(app, [app, .. others], CancellationToken.None);

    private static IEnumerable<(string Path, LeftoverConfidence Confidence)> Summary(IEnumerable<LeftoverItem> items) =>
        items.Select(item => (item.Path, item.Confidence));

    [Fact]
    public void Finds_the_install_folder_and_app_data_folders_with_their_sizes()
    {
        _files.AddFile($@"{ProgramFiles}\Contoso\Paint\paint.exe", 1000)
            .AddFile($@"{ProgramFiles}\Contoso\Paint\data\brushes.dat", 500)
            .AddFile($@"{Roaming}\Contoso Paint\settings.json", 20)
            .AddDirectory($@"{Local}\Paint 3");

        var items = Scan(Paint);

        items.Should().ContainSingle(item => item.Path == $@"{ProgramFiles}\Contoso\Paint")
            .Which.Should().Match<LeftoverItem>(item =>
                item.Reason == LeftoverReason.InstallFolder && item.SizeBytes == 1500 && item.Confidence == LeftoverConfidence.High);
        Summary(items).Should().Contain(($@"{Roaming}\Contoso Paint", LeftoverConfidence.High));
        Summary(items).Should().Contain(($@"{Local}\Paint 3", LeftoverConfidence.Medium));
    }

    [Fact]
    public void Offers_the_publisher_folder_only_when_no_other_app_of_that_publisher_is_installed()
    {
        _files.AddFile($@"{Roaming}\Contoso\Paint\settings.json");

        Summary(Scan(Paint)).Should().Contain([
            ($@"{Roaming}\Contoso\Paint", LeftoverConfidence.High),
            ($@"{Roaming}\Contoso", LeftoverConfidence.Medium),
        ]);

        var otherContosoApp = Viewer with { Id = "other", Publisher = "Contoso, Ltd.", DisplayName = "Contoso Sketch", InstallLocation = null };
        Summary(Scan(Paint, otherContosoApp)).Should().NotContain(item => item.Path == $@"{Roaming}\Contoso");
    }

    [Fact]
    public void Never_offers_a_publisher_folder_that_holds_something_else()
    {
        _files.AddFile($@"{Roaming}\Contoso\Paint\settings.json").AddFile($@"{Roaming}\Contoso\Shared\keys.dat");

        Scan(Paint).Select(item => item.Path).Should().Contain($@"{Roaming}\Contoso\Paint").And.NotContain($@"{Roaming}\Contoso");
    }

    [Fact]
    public void Never_offers_shared_folders_or_folders_of_other_apps()
    {
        var shared = Paint with { InstallLocation = ProgramFiles + @"\Common Files" };
        _files.AddDirectory(ProgramFiles + @"\Common Files\Paint")
            .AddDirectory($@"{Roaming}\Microsoft")
            .AddDirectory($@"{Roaming}\Fabrikam Viewer")
            .AddDirectory($@"{ProgramFiles}\Fabrikam Viewer\Paint");

        var items = Scan(shared, Viewer);

        items.Select(item => item.Path).Should().NotContain(path =>
            path.EndsWith("Common Files", StringComparison.Ordinal) ||
            path.Contains("Microsoft", StringComparison.Ordinal) ||
            path.Contains("Fabrikam", StringComparison.Ordinal));
    }

    [Fact]
    public void Never_offers_a_folder_that_holds_another_apps_install_folder()
    {
        var nested = Viewer with { InstallLocation = $@"{Roaming}\Contoso Paint\plugins\viewer" };
        _files.AddDirectory($@"{Roaming}\Contoso Paint\plugins\viewer");

        Scan(Paint, nested).Select(item => item.Path).Should().NotContain($@"{Roaming}\Contoso Paint");
    }

    [Fact]
    public void Never_offers_folders_named_after_another_installed_app()
    {
        var paintPro = Viewer with { DisplayName = "Contoso Paint 3.0 Pro", InstallLocation = null };
        _files.AddDirectory($@"{Roaming}\Contoso Paint Pro").AddDirectory($@"{Roaming}\Contoso Paint");
        var sameName = Viewer with { DisplayName = "Contoso Paint 2.0", InstallLocation = null };

        Scan(Paint, paintPro).Select(item => item.Path).Should().Contain($@"{Roaming}\Contoso Paint").And.NotContain($@"{Roaming}\Contoso Paint Pro");
        Scan(Paint, sameName).Select(item => item.Path).Should().NotContain($@"{Roaming}\Contoso Paint");
    }

    [Fact]
    public void Ignores_an_install_location_shared_with_another_app()
    {
        var vendor = Paint with { InstallLocation = $@"{ProgramFiles}\Contoso" };
        var sibling = Viewer with { InstallLocation = $@"{ProgramFiles}\Contoso" };
        _files.AddDirectory($@"{ProgramFiles}\Contoso\Paint");

        Scan(vendor, sibling).Select(item => item.Path).Should().NotContain($@"{ProgramFiles}\Contoso");
    }

    [Fact]
    public void Finds_shortcuts_to_the_app_and_broken_shortcuts_named_after_it()
    {
        _files.AddFile($@"{StartMenu}\Contoso Paint\Contoso Paint.lnk")
            .AddFile($@"{StartMenu}\Tools\Paint.lnk")
            .AddFile($@"{StartMenu}\Tools\Uninstall.lnk")
            .AddFile($@"{Desktop}\Paint.lnk")
            .AddFile($@"{Desktop}\Viewer.lnk")
            .AddFile($@"{ProgramFiles}\Fabrikam Viewer\viewer.exe");
        _shortcuts.Add($@"{StartMenu}\Tools\Paint.lnk", Paint.IconPath)
            .Add($@"{StartMenu}\Tools\Uninstall.lnk", $@"{ProgramFiles}\Contoso\Paint\uninstall.exe")
            .Add($@"{Desktop}\Paint.lnk", @"X:\Elsewhere\paint.exe")
            .Add($@"{Desktop}\Viewer.lnk", $@"{ProgramFiles}\Fabrikam Viewer\viewer.exe");

        Summary(Scan(Paint, Viewer)).Should().BeEquivalentTo([
            ($@"{StartMenu}\Contoso Paint", LeftoverConfidence.High),
            ($@"{Desktop}\Paint.lnk", LeftoverConfidence.Medium),
            ($@"{StartMenu}\Tools\Paint.lnk", LeftoverConfidence.High),
            ($@"{StartMenu}\Tools\Uninstall.lnk", LeftoverConfidence.High),
        ]);
    }

    [Fact]
    public void Finds_registry_keys_in_every_view_and_the_leftover_uninstall_entry()
    {
        _registry.Set(RegistryRoot.CurrentUser, RegistryBitness.Bit64, @"Software\Contoso\Paint", ("Theme", "dark"))
            .Set(RegistryRoot.CurrentUser, RegistryBitness.Bit64, @"Software\Contoso\Licensing", ("Key", "x"))
            .Set(RegistryRoot.LocalMachine, RegistryBitness.Bit32, @"Software\Contoso Paint", ("Path", "x"))
            .Set(RegistryRoot.LocalMachine, RegistryBitness.Bit64, @"Software\Microsoft\Paint", ("x", 1))
            .Set(RegistryRoot.LocalMachine, RegistryBitness.Bit64, $@"{RegistryAppInventory.UninstallKeyPath}\ContosoPaint", ("x", 1));

        var keys = Scan(Paint).Where(item => item.Kind == LeftoverKind.RegistryKey).ToList();

        Summary(keys).Should().BeEquivalentTo([
            (@"HKEY_CURRENT_USER\Software\Contoso\Paint", LeftoverConfidence.High),
            (@"HKEY_LOCAL_MACHINE\Software\WOW6432Node\Contoso Paint", LeftoverConfidence.High),
            ($@"HKEY_LOCAL_MACHINE\{RegistryAppInventory.UninstallKeyPath}\ContosoPaint", LeftoverConfidence.High),
        ]);
        keys.Should().ContainSingle(key => key.Reason == LeftoverReason.UninstallEntry)
            .Which.RegistryKey.Should().Be(new RegistryLocation(
                RegistryRoot.LocalMachine, RegistryBitness.Bit64, $@"{RegistryAppInventory.UninstallKeyPath}\ContosoPaint"));
    }

    [Fact]
    public void Lists_each_item_once()
    {
        _files.AddFile($@"{ProgramFiles}\Contoso\Paint\paint.exe").AddFile($@"{Roaming}\Contoso Paint\cache\a.bin");

        var items = Scan(Paint);

        items.Select(item => item.Path).Should().OnlyHaveUniqueItems();
        items.Should().NotContain(item => item.Path.Contains(@"\cache", StringComparison.Ordinal));
    }

    [Fact]
    public void Finds_nothing_for_an_app_without_traces()
    {
        Scan(Paint).Should().BeEmpty();
    }

    private static readonly InstalledApp Notes = new()
    {
        Id = "package:Contoso.Notes_abc123",
        KeyName = "Contoso.Notes_abc123",
        DisplayName = "Contoso Notes",
        Publisher = "Contoso Ltd.",
        InstallLocation = $@"{ProgramFiles}\WindowsApps\Contoso.Notes_1.0.0.0_x64__abc123",
        IconPath = $@"{ProgramFiles}\WindowsApps\Contoso.Notes_1.0.0.0_x64__abc123\logo.png",
        Scope = AppScope.User,
        Kind = AppKind.Package,
        PackageFullName = "Contoso.Notes_1.0.0.0_x64__abc123",
        PackageFamilyName = "Contoso.Notes_abc123",
    };

    [Fact]
    public void Finds_the_data_folder_a_removed_package_left_behind()
    {
        _files.AddFile($@"{Local}\Packages\Contoso.Notes_abc123\LocalState\notes.db", 300)
            .AddDirectory($@"{Local}\Packages\Fabrikam.Reader_xyz789");

        var items = Scan(Notes);

        items.Should().ContainSingle().Which.Should().Be(
            new LeftoverItem(LeftoverKind.Folder, $@"{Local}\Packages\Contoso.Notes_abc123", LeftoverConfidence.High, LeftoverReason.PackageData)
            {
                SizeBytes = 300,
            });
    }

    [Fact]
    public void Never_offers_the_windows_apps_folder_of_a_package()
    {
        _files.AddFile($@"{ProgramFiles}\WindowsApps\Contoso.Notes_1.0.0.0_x64__abc123\notes.exe", 1000);

        Scan(Notes).Should().BeEmpty();
    }
}
