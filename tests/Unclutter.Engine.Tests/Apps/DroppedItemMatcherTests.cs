using Unclutter.Core.Apps;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Tests.Fakes;

namespace Unclutter.Engine.Tests.Apps;

public class DroppedItemMatcherTests
{
    private const string ProductCode = "{12345678-ABCD-4ABC-8ABC-1234567890AB}";

    private static readonly string ProgramFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

    private static readonly InstalledApp Editor = new()
    {
        Id = "editor", KeyName = "editor", DisplayName = "Contoso Editor",
        InstallLocation = @"D:\Apps\Contoso Editor",
        IconPath = @"D:\Apps\Contoso Editor\editor.exe",
        UninstallString = "\"D:\\Apps\\Contoso Editor\\uninstall.exe\" /x",
    };

    private static readonly InstalledApp EditorPlugin = new()
    {
        Id = "plugin", KeyName = "plugin", DisplayName = "Contoso Editor Plugin",
        InstallLocation = @"D:\Apps\Contoso Editor\plugins\spell",
        UninstallString = @"D:\Apps\Contoso Editor\plugins\spell\remove.exe",
    };

    private static readonly InstalledApp NoLocation = new()
    {
        Id = "player", KeyName = "player", DisplayName = "Fabrikam Player",
        IconPath = @"D:\Tools\Fabrikam\player.exe,0",
        UninstallString = @"D:\Tools\Fabrikam\unins000.exe",
    };

    private static readonly InstalledApp MsiApp = new()
    {
        Id = "msi", KeyName = ProductCode, DisplayName = "Northwind Suite", ProductCode = ProductCode,
        UninstallString = $"MsiExec.exe /X{ProductCode}",
    };

    private static readonly InstalledApp SloppyApp = new()
    {
        Id = "sloppy", KeyName = "sloppy", DisplayName = "Sloppy Installer App",
        InstallLocation = ProgramFiles,
    };

    private static readonly InstalledApp[] Apps = [SloppyApp, MsiApp, NoLocation, EditorPlugin, Editor];

    private readonly InMemoryFileSystem _files = new InMemoryFileSystem()
        .AddFile(@"D:\Apps\Contoso Editor\editor.exe")
        .AddFile(@"D:\Apps\Contoso Editor\bin\helper.exe")
        .AddFile(@"D:\Apps\Contoso Editor\plugins\spell\spell.exe")
        .AddFile(@"D:\Apps\Contoso Editor\readme.txt")
        .AddFile(@"D:\Tools\Fabrikam\player.exe")
        .AddFile(@"D:\Tools\Fabrikam\unins000.exe")
        .AddFile(@"D:\Other\unknown.exe")
        .AddFile(Path.Combine(ProgramFiles, "stray.exe"));

    private readonly FakeShortcutResolver _shortcuts = new();

    private AppMatchResult Match(string path) => new DroppedItemMatcher(_files, _shortcuts).Match(path, Apps);

    [Fact]
    public void Matches_the_main_program_by_its_icon()
    {
        Match(@"D:\Apps\Contoso Editor\editor.exe").App.Should().Be(Editor);
    }

    [Fact]
    public void Matches_a_program_inside_the_install_folder()
    {
        Match(@"D:\Apps\Contoso Editor\bin\helper.exe").App.Should().Be(Editor);
    }

    [Fact]
    public void Prefers_the_most_specific_install_folder()
    {
        Match(@"D:\Apps\Contoso Editor\plugins\spell\spell.exe").App.Should().Be(EditorPlugin);
    }

    [Fact]
    public void Matches_the_install_folder_itself()
    {
        Match(@"D:\Apps\Contoso Editor\").App.Should().Be(Editor);
    }

    [Fact]
    public void Matches_by_the_icon_or_uninstaller_folder_when_the_install_location_is_missing()
    {
        Match(@"D:\Tools\Fabrikam").App.Should().Be(NoLocation);
        Match(@"D:\Tools\Fabrikam\unins000.exe").App.Should().Be(NoLocation);
    }

    [Fact]
    public void Follows_shortcuts_to_their_target()
    {
        _shortcuts.Add(@"C:\Users\Public\Desktop\Editor.lnk", @"D:\Apps\Contoso Editor\editor.exe");

        Match(@"C:\Users\Public\Desktop\Editor.lnk").App.Should().Be(Editor);
    }

    [Fact]
    public void Matches_advertised_msi_shortcuts_by_product_code()
    {
        _shortcuts.Add(@"C:\Start\Suite.lnk", targetPath: null, productCode: ProductCode);

        Match(@"C:\Start\Suite.lnk").App.Should().Be(MsiApp);
    }

    [Fact]
    public void Reports_shortcuts_that_cannot_be_read()
    {
        Match(@"C:\Start\Broken.lnk").Status.Should().Be(AppMatchStatus.ShortcutNotResolved);
    }

    [Fact]
    public void Reports_items_that_are_not_programs_or_folders()
    {
        Match(@"D:\Apps\Contoso Editor\readme.txt").Status.Should().Be(AppMatchStatus.UnsupportedItem);
        Match(@"D:\Apps\Contoso Editor\missing.exe").Status.Should().Be(AppMatchStatus.UnsupportedItem);
    }

    [Fact]
    public void Reports_no_match_for_unrelated_programs()
    {
        Match(@"D:\Other\unknown.exe").Status.Should().Be(AppMatchStatus.NoMatch);
    }

    [Fact]
    public void Never_matches_through_a_shared_folder()
    {
        _files.AddDirectory(ProgramFiles);

        Match(ProgramFiles).Status.Should().Be(AppMatchStatus.NoMatch);
        Match(Path.Combine(ProgramFiles, "stray.exe")).Status.Should().Be(AppMatchStatus.NoMatch);
    }

    [Fact]
    public void Ignores_a_vendor_folder_that_several_apps_report_as_their_install_location()
    {
        var studio = new InstalledApp
        {
            Id = "studio", KeyName = "studio", DisplayName = "Litware Studio 2026",
            InstallLocation = @"D:\Litware", IconPath = @"D:\Common\Litware\studio.ico",
        };
        var viewer = new InstalledApp
        {
            Id = "viewer", KeyName = "viewer", DisplayName = "Litware Viewer",
            InstallLocation = @"D:\Litware", IconPath = @"D:\Litware\Litware Viewer\Resources\viewer.ico",
        };
        _files.AddFile(@"D:\Litware\Litware Viewer\viewer.exe").AddFile(@"D:\Litware\Litware Studio 2026\studio.exe");

        var matcher = new DroppedItemMatcher(_files, _shortcuts);

        matcher.Match(@"D:\Litware\Litware Viewer\viewer.exe", [studio, viewer]).App.Should().Be(viewer);
        matcher.Match(@"D:\Litware\Litware Studio 2026\studio.exe", [studio, viewer]).App.Should().Be(studio);
        matcher.Match(@"D:\Litware", [studio, viewer]).Status.Should().Be(AppMatchStatus.NoMatch);
    }

    [Fact]
    public void Prefers_the_app_named_after_the_folder_when_both_have_files_there()
    {
        var sync = new InstalledApp
        {
            Id = "sync", KeyName = "sync", DisplayName = "Tailspin Sync",
            IconPath = @"D:\Apps\Tailspin Sync\2.0\setup.exe",
        };
        var gallery = new InstalledApp
        {
            Id = "gallery", KeyName = "gallery", DisplayName = "Gallery",
            IconPath = @"D:\Apps\Tailspin Sync\gallery.exe",
        };
        _files.AddFile(@"D:\Apps\Tailspin Sync\sync.exe");

        new DroppedItemMatcher(_files, _shortcuts).Match(@"D:\Apps\Tailspin Sync\sync.exe", [gallery, sync])
            .App.Should().Be(sync);
    }

    [Fact]
    public void Chooses_no_app_when_two_are_equally_likely()
    {
        var first = new InstalledApp { Id = "1", KeyName = "1", DisplayName = "First", IconPath = @"D:\Shared Tools\first.ico" };
        var second = new InstalledApp { Id = "2", KeyName = "2", DisplayName = "Second", IconPath = @"D:\Shared Tools\second.ico" };
        _files.AddFile(@"D:\Shared Tools\tool.exe");

        new DroppedItemMatcher(_files, _shortcuts).Match(@"D:\Shared Tools\tool.exe", [first, second])
            .Status.Should().Be(AppMatchStatus.NoMatch);
    }

    [Theory]
    [InlineData("Northwind Notes", "Northwind Notes", true)]
    [InlineData("Northwind Notes 2.1 (x64)", "Northwind Notes", true)]
    [InlineData("Northwind Notes Plus", "Northwind Notes", false)]
    [InlineData("Northwind Notes", "No", false)]
    public void Recognizes_folders_named_after_the_app(string displayName, string folderName, bool expected)
    {
        DroppedItemMatcher.IsNamedAfter(displayName, folderName).Should().Be(expected);
    }
}
