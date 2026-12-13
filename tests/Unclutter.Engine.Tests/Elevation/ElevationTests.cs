using Unclutter.Core;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Apps;
using Unclutter.Core.Cleanup;
using Unclutter.Core.Leftovers;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Cleanup;
using Unclutter.Engine.Elevation;
using Unclutter.Engine.Tests.Fakes;
using Unclutter.Engine.Uninstall;

namespace Unclutter.Engine.Tests.Elevation;

public class ElevationTests
{
    private const string Profile = @"X:\Users\Test";

    private readonly InMemoryFileSystem _files = new();
    private readonly FakeCleanupTargets _targets = new();
    private readonly FakeProcessRunner _processes = new();
    private readonly FakeInventory _inventory = new();
    private readonly UnclutterOptions _options = new() { BackupFolder = $@"{Profile}\Backups" };
    private readonly FakeHelper _helper = new();

    private static readonly InstalledApp MachineApp = new()
    {
        Id = @"HKLM64\Paint",
        KeyName = "Paint",
        DisplayName = "Contoso Paint",
        UninstallString = @"X:\Program Files\Paint\uninstall.exe",
        InstallLocation = @"X:\Program Files\Paint",
        Scope = AppScope.Machine,
    };

    private static readonly InstalledApp UserApp = MachineApp with { Id = @"HKCU\Notes", KeyName = "Notes", DisplayName = "Notes", Scope = AppScope.User };

    private static readonly HelperSettings Settings = new(QuietUninstall: false, UseRecycleBin: true, BackUpRegistry: true, ProtectedApps: []);

    private UninstallRunner Runner() =>
        new(_processes, new FakePackageManager(), _inventory, new QuietCommandBuilder(_files), _options);

    private CleanupService Cleanup() => new(_targets, _targets, _files, _options, TimeProvider.System);

    private HelperRequestHandler Handler() => new(_inventory, Runner(), Cleanup(), _options, Profile);

    private static LeftoverItem Folder(string path) => new(LeftoverKind.Folder, path, LeftoverConfidence.High, LeftoverReason.NamedAfterApp);

    private static LeftoverItem Key(RegistryRoot root, string path)
    {
        var location = new RegistryLocation(root, RegistryBitness.Bit64, path);
        return new LeftoverItem(LeftoverKind.RegistryKey, location.ToString(), LeftoverConfidence.High, LeftoverReason.NamedAfterApp) { RegistryKey = location };
    }

    [Fact]
    public async Task The_helper_runs_only_uninstallers_of_apps_installed_for_all_users_that_it_finds_itself()
    {
        _inventory.Apps.AddRange([MachineApp, UserApp, MachineApp with { Id = @"HKLM64\Driver", KeyName = "Driver", IsProtected = true }]);
        var handler = Handler();
        var token = TestContext.Current.CancellationToken;

        await handler.Invoking(h => h.UninstallAsync(new UninstallRequest(1, UserApp.Id, false, Settings), token))
            .Should().ThrowAsync<HelperRefusedException>();
        await handler.Invoking(h => h.UninstallAsync(new UninstallRequest(2, @"HKLM64\Driver", false, Settings), token))
            .Should().ThrowAsync<HelperRefusedException>();
        await handler.Invoking(h => h.UninstallAsync(new UninstallRequest(3, @"HKLM64\Missing", false, Settings), token))
            .Should().ThrowAsync<HelperRefusedException>();
        _processes.Started.Should().BeEmpty();

        await handler.UninstallAsync(new UninstallRequest(4, MachineApp.Id, false, Settings), token);
        _processes.Started.Should().Equal((@"X:\Program Files\Paint\uninstall.exe", string.Empty));
    }

    [Fact]
    public void The_helper_removes_only_what_needs_administrator_rights_and_no_installed_app_uses()
    {
        _inventory.Apps.Add(MachineApp);
        var allowed = new[] { Folder(@"X:\ProgramData\Old Tool"), Key(RegistryRoot.LocalMachine, @"Software\Old Tool") };
        var refused = new[]
        {
            Folder($@"{Profile}\AppData\Roaming\Old Tool"),
            Key(RegistryRoot.CurrentUser, @"Software\Old Tool"),
            Folder(@"X:\Program Files\Paint\plugins"),
            Folder(@"X:\Program Files"),
            Folder(@"\\server\share\Old Tool"),
            Key(RegistryRoot.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Paint"),
        };

        var result = Handler().Clean(new CleanRequest(1, [.. allowed, .. refused], Settings), CancellationToken.None);

        result.Removed.Should().Equal(allowed);
        result.Failed.Select(failed => failed.Item).Should().BeEquivalentTo(refused);
        result.Failed.Should().OnlyContain(failed => failed.Reason == CleanupFailure.Protected);
    }

    [Fact]
    public async Task Uninstalls_apps_installed_for_all_users_in_the_helper_and_others_here()
    {
        var runner = new ElevatingUninstallRunner(Runner(), _helper, new ElevationContext(false, Profile), _options);
        var token = TestContext.Current.CancellationToken;

        await runner.RunAsync(MachineApp, token, withWindow: true);
        await runner.RunAsync(UserApp, token);

        _helper.Uninstalled.Should().Equal("Contoso Paint with window");
        _processes.Started.Should().ContainSingle();
    }

    [Fact]
    public async Task Reports_when_the_user_does_not_give_administrator_permission()
    {
        _helper.Declines = true;
        var runner = new ElevatingUninstallRunner(Runner(), _helper, new ElevationContext(false, Profile), _options);

        var result = await runner.RunAsync(MachineApp, TestContext.Current.CancellationToken);

        result.Outcome.Should().Be(UninstallOutcome.ElevationDeclined);
    }

    [Fact]
    public async Task Does_everything_here_when_already_elevated_or_in_a_dry_run()
    {
        await new ElevatingUninstallRunner(Runner(), _helper, new ElevationContext(true, Profile), _options)
            .RunAsync(MachineApp, TestContext.Current.CancellationToken);
        _options.DryRun = true;
        await new ElevatingUninstallRunner(Runner(), _helper, new ElevationContext(false, Profile), _options)
            .RunAsync(MachineApp, TestContext.Current.CancellationToken);

        _helper.Uninstalled.Should().BeEmpty();
    }

    [Fact]
    public void Removes_profile_items_here_and_sends_the_rest_to_the_helper()
    {
        var mine = Folder($@"{Profile}\AppData\Roaming\Old Tool");
        var machine = Folder(@"X:\ProgramData\Old Tool");
        var cleanup = new ElevatingCleanupService(Cleanup(), _helper, new ElevationContext(false, Profile), _options);

        var result = cleanup.Clean([mine, machine], CancellationToken.None);

        _helper.Cleaned.Should().Equal(machine);
        result.Removed.Should().Equal(mine, machine);
    }

    [Fact]
    public void Marks_the_helper_items_as_not_removed_when_permission_is_not_given()
    {
        _helper.Declines = true;
        var machine = Key(RegistryRoot.LocalMachine, @"Software\Old Tool");
        var cleanup = new ElevatingCleanupService(Cleanup(), _helper, new ElevationContext(false, Profile), _options);

        var result = cleanup.Clean([machine], CancellationToken.None);

        result.Removed.Should().BeEmpty();
        result.Failed.Should().Equal(new FailedLeftover(machine, CleanupFailure.ElevationDeclined));
    }

    [Fact]
    public async Task Messages_survive_the_pipe_and_unknown_ones_are_refused()
    {
        var token = TestContext.Current.CancellationToken;
        using var stream = new MemoryStream();
        var request = new CleanRequest(7, [Key(RegistryRoot.LocalMachine, @"Software\Old Tool") with { SizeBytes = 5 }], Settings);
        await HelperChannel.WriteAsync(stream, request, token);
        await HelperChannel.WriteAsync(stream, new UninstallResponse(8, new UninstallResult(UninstallOutcome.Removed, new UninstallCommand("a.exe", "/S", Quiet: true), 0)), token);
        stream.Position = 0;

        var read = (CleanRequest?)await HelperChannel.ReadRequestAsync(stream, token);
        read!.Items.Should().Equal(request.Items);
        read.Settings.Should().BeEquivalentTo(Settings);
        (await HelperChannel.ReadResponseAsync(stream, token)).Should().BeOfType<UninstallResponse>()
            .Which.Result.Command.Should().Be(new UninstallCommand("a.exe", "/S", Quiet: true));
        (await HelperChannel.ReadRequestAsync(stream, token)).Should().BeNull();

        using var bad = new MemoryStream([5, 0, 0, 0, .. "{\"x\"}"u8.ToArray()]);
        await FluentActions.Awaiting(() => HelperChannel.ReadRequestAsync(bad, token)).Should().ThrowAsync<InvalidDataException>();
        using var unknown = new MemoryStream();
        var json = "{\"type\":\"run\",\"Id\":1,\"Command\":\"cmd.exe\"}"u8.ToArray();
        unknown.Write([(byte)json.Length, 0, 0, 0, .. json]);
        unknown.Position = 0;
        await FluentActions.Awaiting(() => HelperChannel.ReadRequestAsync(unknown, token)).Should().ThrowAsync<InvalidDataException>();
        using var huge = new MemoryStream([0, 0, 0, 0x7F]);
        await FluentActions.Awaiting(() => HelperChannel.ReadRequestAsync(huge, token)).Should().ThrowAsync<InvalidDataException>();
    }

    private sealed class FakeInventory : IAppInventory
    {
        public List<InstalledApp> Apps { get; } = [];

        public IReadOnlyList<InstalledApp> GetInstalledApps() => Apps;
    }

    private sealed class FakeHelper : IElevatedHelper
    {
        public bool Declines { get; set; }

        public List<string> Uninstalled { get; } = [];

        public List<LeftoverItem> Cleaned { get; } = [];

        public Task<UninstallResult> UninstallAsync(InstalledApp app, bool withWindow, CancellationToken cancellationToken)
        {
            if (Declines)
            {
                throw new ElevationDeclinedException();
            }

            Uninstalled.Add(withWindow ? $"{app.DisplayName} with window" : app.DisplayName);
            return Task.FromResult(new UninstallResult(UninstallOutcome.Removed));
        }

        public Task<CleanupResult> CleanAsync(IReadOnlyList<LeftoverItem> items, CancellationToken cancellationToken)
        {
            if (Declines)
            {
                throw new ElevationDeclinedException();
            }

            Cleaned.AddRange(items);
            return Task.FromResult(new CleanupResult(items, [], null, DryRun: false));
        }
    }
}
