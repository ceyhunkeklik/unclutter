using Unclutter.Core.Apps;
using Unclutter.Engine.Processes;
using Unclutter.Engine.Tests.Fakes;

namespace Unclutter.Engine.Tests.Processes;

public class AppProcessCloserTests
{
    private readonly FakeRunningProcesses _processes = new();

    private static readonly InstalledApp Editor = new()
    {
        Id = "editor",
        KeyName = "editor",
        DisplayName = "Contoso Editor",
        InstallLocation = @"X:\Apps\Contoso Editor",
        IconPath = @"X:\Apps\Contoso Editor\editor.exe",
        UninstallString = @"""X:\Apps\Contoso Editor\uninstall.exe"" /S",
    };

    private static readonly InstalledApp Viewer = new()
    {
        Id = "viewer",
        KeyName = "viewer",
        DisplayName = "Fabrikam Viewer",
        InstallLocation = @"X:\Apps\Contoso Editor\plugins\viewer",
    };

    private AppProcessCloser Closer => new(_processes);

    [Fact]
    public void Finds_processes_by_where_their_program_lives()
    {
        var main = _processes.Start(1, @"X:\Apps\Contoso Editor\editor.exe");
        var helper = _processes.Start(2, @"X:\Apps\Contoso Editor\bin\helper.exe");
        _processes.Start(3, @"X:\Other\editor.exe");
        _processes.Start(4, @"X:\Apps\Contoso Editor\uninstall.exe");
        _processes.Start(5, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe"));

        Closer.FindRunning(Editor, [Editor]).Should().BeEquivalentTo([main, helper]);
    }

    [Fact]
    public void Finds_programs_next_to_the_icon_when_the_install_location_is_unknown()
    {
        var app = Editor with { InstallLocation = null };
        var main = _processes.Start(1, @"X:\Apps\Contoso Editor\editor.exe");
        var helper = _processes.Start(2, @"X:\Apps\Contoso Editor\updater.exe");

        Closer.FindRunning(app, [app]).Should().BeEquivalentTo([main, helper]);
    }

    [Fact]
    public void Never_finds_processes_of_another_app_or_unclutter_itself()
    {
        _processes.Start(Environment.ProcessId, @"X:\Apps\Contoso Editor\editor.exe");
        _processes.Start(2, @"X:\Apps\Contoso Editor\plugins\viewer\viewer.exe");

        // The editor's folder holds the viewer's install folder, so only the icon's own program counts.
        Closer.FindRunning(Editor, [Editor, Viewer]).Should().BeEmpty();
    }

    [Fact]
    public void Never_finds_processes_through_a_shared_install_location()
    {
        var app = Editor with { InstallLocation = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), IconPath = null };
        _processes.Start(1, Path.Combine(app.InstallLocation!, "Other", "other.exe"));

        Closer.FindRunning(app, [app]).Should().BeEmpty();
    }

    [Fact]
    public async Task Closes_processes_politely()
    {
        var main = _processes.Start(1, @"X:\Apps\Contoso Editor\editor.exe");

        var remaining = await Closer.CloseAsync([main], force: false, TimeSpan.FromSeconds(1), CancellationToken.None);

        remaining.Should().BeEmpty();
        _processes.Log.Should().Equal("close 1");
    }

    [Fact]
    public async Task Reports_processes_that_do_not_close_and_kills_them_when_forced()
    {
        var main = _processes.Start(1, @"X:\Apps\Contoso Editor\editor.exe", stubborn: true);

        var remaining = await Closer.CloseAsync([main], force: false, TimeSpan.Zero, CancellationToken.None);
        remaining.Should().Equal(main);

        remaining = await Closer.CloseAsync(remaining, force: true, TimeSpan.Zero, CancellationToken.None);
        remaining.Should().BeEmpty();
        _processes.Log.Should().Equal("close 1", "kill 1");
    }

    [Fact]
    public async Task Does_not_mistake_a_new_process_that_reuses_an_id()
    {
        var main = _processes.Start(1, @"X:\Apps\Contoso Editor\editor.exe");
        _processes.Kill(main);
        _processes.Start(1, @"X:\Other\tool.exe");

        var remaining = await Closer.CloseAsync([main], force: true, TimeSpan.Zero, CancellationToken.None);

        remaining.Should().BeEmpty();
        _processes.Log.Should().Equal("kill 1");
    }
}
