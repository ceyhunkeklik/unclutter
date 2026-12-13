using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Apps;
using Unclutter.Engine.Tests.Fakes;
using Unclutter.Engine.Uninstall;

namespace Unclutter.Engine.Tests.Uninstall;

public class UninstallRunnerTests
{
    private const string KeyPath = RegistryAppInventory.UninstallKeyPath + @"\Contoso.Editor";

    private readonly InMemoryRegistry _registry = new();
    private readonly FakeProcessRunner _processes = new();

    public UninstallRunnerTests()
    {
        _registry.Set(
            RegistryRoot.LocalMachine,
            RegistryBitness.Bit64,
            KeyPath,
            ("DisplayName", "Contoso Editor"),
            ("UninstallString", "\"C:\\Apps\\Contoso\\uninstall.exe\" /x"));
    }

    private InstalledApp App => new RegistryAppInventory(_registry, new UnclutterOptions()).GetInstalledApps().Single();

    private readonly FakePackageManager _packages = new();

    private UninstallRunner Runner(bool dryRun = false) =>
        new(_processes, _packages, Inventory(), new QuietCommandBuilder(new InMemoryFileSystem()), new UnclutterOptions { DryRun = dryRun });

    private CombinedAppInventory Inventory() =>
        new(new RegistryAppInventory(_registry, new UnclutterOptions()), new PackageAppInventory(_packages, new UnclutterOptions()));

    private InstalledApp Package()
    {
        _packages.Add("Contoso.Notes_abc123", "Contoso Notes");
        return new PackageAppInventory(_packages, new UnclutterOptions()).GetInstalledApps().Single();
    }

    [Fact]
    public async Task Removes_an_app_package_through_windows_without_starting_a_program()
    {
        var package = Package();

        var result = await Runner().RunAsync(package, CancellationToken.None);

        result.Outcome.Should().Be(UninstallOutcome.Removed);
        _packages.Removed.Should().Equal("Contoso.Notes_1.0.0.0_x64__abc123");
        _processes.Started.Should().BeEmpty();
    }

    [Fact]
    public async Task Reports_why_windows_could_not_remove_a_package()
    {
        var package = Package();
        _packages.FailWith = "Package is in use (0x80073D02)";

        var result = await Runner().RunAsync(package, CancellationToken.None);

        result.Outcome.Should().Be(UninstallOutcome.Failed);
        result.Error.Should().Be("Package is in use (0x80073D02)");
        _packages.Packages.Should().ContainSingle();
    }

    [Fact]
    public async Task A_dry_run_leaves_the_package_installed()
    {
        var package = Package();

        var result = await Runner(dryRun: true).RunAsync(package, CancellationToken.None);

        result.Outcome.Should().Be(UninstallOutcome.DryRun);
        _packages.Removed.Should().BeEmpty();
    }

    [Fact]
    public async Task Never_removes_a_protected_package()
    {
        _packages.Add("Microsoft.Photos_8wekyb3d8bbwe", "Photos", publisher: "Microsoft Corporation");
        var photos = new PackageAppInventory(_packages, new UnclutterOptions()).GetInstalledApps().Single();

        await Runner().Invoking(runner => runner.RunAsync(photos, CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>();
        _packages.Removed.Should().BeEmpty();
    }

    private void RemoveAppOnRun() =>
        _processes.OnRun = () => _registry.Remove(RegistryRoot.LocalMachine, RegistryBitness.Bit64, KeyPath);

    [Fact]
    public async Task Reports_removed_when_the_app_is_gone_afterwards()
    {
        RemoveAppOnRun();
        var app = App;

        var result = await Runner().RunAsync(app, CancellationToken.None);

        result.Outcome.Should().Be(UninstallOutcome.Removed);
        result.ExitCode.Should().Be(0);
        _processes.Started.Should().Equal((@"C:\Apps\Contoso\uninstall.exe", "/x"));
    }

    [Fact]
    public async Task Reports_not_removed_when_the_app_is_still_registered()
    {
        _processes.Behavior = () => 1602;

        var result = await Runner().RunAsync(App, CancellationToken.None);

        result.Outcome.Should().Be(UninstallOutcome.NotRemoved);
        result.ExitCode.Should().Be(1602);
    }

    [Fact]
    public async Task Reports_when_a_restart_is_required()
    {
        RemoveAppOnRun();
        _processes.Behavior = () => 3010;

        var result = await Runner().RunAsync(App, CancellationToken.None);

        result.RestartRequired.Should().BeTrue();
    }

    [Fact]
    public async Task Runs_nothing_in_dry_run_mode()
    {
        var result = await Runner(dryRun: true).RunAsync(App, CancellationToken.None);

        result.Outcome.Should().Be(UninstallOutcome.DryRun);
        result.Command.Should().NotBeNull();
        _processes.Started.Should().BeEmpty();
    }

    [Fact]
    public async Task Reports_a_timeout()
    {
        _processes.Behavior = () => throw new TimeoutException();

        (await Runner().RunAsync(App, CancellationToken.None)).Outcome.Should().Be(UninstallOutcome.TimedOut);
    }

    [Fact]
    public async Task Reports_cancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        (await Runner().RunAsync(App, cancellation.Token)).Outcome.Should().Be(UninstallOutcome.Cancelled);
    }

    [Fact]
    public async Task Reports_an_uninstaller_that_cannot_start()
    {
        _processes.Behavior = () => throw new System.ComponentModel.Win32Exception(2);

        (await Runner().RunAsync(App, CancellationToken.None)).Outcome.Should().Be(UninstallOutcome.Failed);
    }

    [Fact]
    public async Task Reports_apps_without_an_uninstaller()
    {
        var app = App with { UninstallString = null };

        (await Runner().RunAsync(app, CancellationToken.None)).Outcome.Should().Be(UninstallOutcome.NoUninstaller);
    }

    [Fact]
    public async Task Never_uninstalls_protected_apps()
    {
        var app = App with { IsProtected = true };

        var act = () => Runner().RunAsync(app, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _processes.Started.Should().BeEmpty();
    }

    [Fact]
    public async Task Never_uninstalls_an_app_the_user_protected_after_it_was_read()
    {
        var app = App;
        var runner = new UninstallRunner(_processes, _packages, Inventory(), new QuietCommandBuilder(new InMemoryFileSystem()), new UnclutterOptions { ProtectedApps = ["contoso editor"] });

        var act = () => runner.RunAsync(app, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _processes.Started.Should().BeEmpty();
    }
}
