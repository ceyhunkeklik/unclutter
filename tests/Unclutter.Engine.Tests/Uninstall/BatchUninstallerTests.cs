using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Uninstall;

namespace Unclutter.Engine.Tests.Uninstall;

public class BatchUninstallerTests
{
    private readonly FakeRunner _runner = new();
    private readonly List<string> _log = [];
    private CancellationToken _stop = TestContext.Current.CancellationToken;

    private static InstalledApp App(string name, bool isProtected = false) =>
        new() { Id = name, KeyName = name, DisplayName = name, IsProtected = isProtected };

    private Task<IReadOnlyList<BatchUpdate>> Run(
        IReadOnlyList<InstalledApp> apps,
        Func<InstalledApp, Task<bool>>? prepare = null,
        Func<InstalledApp, Task<bool>>? retryWithWindow = null) =>
        new BatchUninstaller(_runner).RunAsync(
            apps,
            prepare ?? (_ => Task.FromResult(true)),
            update => _log.Add($"{update.App.DisplayName} {update.Status}"),
            retryWithWindow ?? (_ => Task.FromResult(false)),
            _stop);

    [Fact]
    public async Task Runs_the_uninstaller_again_with_its_window_when_the_user_agrees()
    {
        _runner.QuietFails.UnionWith(["A", "B"]);

        var results = await Run([App("A"), App("B")], retryWithWindow: app => Task.FromResult(app.DisplayName == "A"));

        _runner.Ran.Should().Equal("A", "A with window", "B");
        results.Select(result => result.Result?.Outcome).Should().Equal(UninstallOutcome.Removed, UninstallOutcome.NotRemoved);
    }

    [Fact]
    public async Task Does_not_offer_the_window_when_the_quiet_uninstall_worked()
    {
        var asked = false;

        await Run([App("A")], retryWithWindow: _ => Task.FromResult(asked = true));

        asked.Should().BeFalse();
    }

    [Fact]
    public async Task Uninstalls_the_apps_one_after_another()
    {
        var results = await Run([App("A"), App("B")]);

        _runner.Ran.Should().Equal("A", "B");
        _log.Should().Equal("A Running", "A Finished", "B Running", "B Finished");
        results.Select(result => result.Result?.Outcome).Should().Equal(UninstallOutcome.Removed, UninstallOutcome.Removed);
    }

    [Fact]
    public async Task Never_runs_the_uninstaller_of_a_protected_app()
    {
        var results = await Run([App("A", isProtected: true), App("B")]);

        _runner.Ran.Should().Equal("B");
        results.Select(result => result.Status).Should().Equal(BatchStatus.Protected, BatchStatus.Finished);
    }

    [Fact]
    public async Task Skips_an_app_when_preparing_it_fails_and_goes_on()
    {
        var results = await Run([App("A"), App("B")], app => Task.FromResult(app.DisplayName != "A"));

        _runner.Ran.Should().Equal("B");
        results.Select(result => result.Status).Should().Equal(BatchStatus.Skipped, BatchStatus.Finished);
    }

    [Fact]
    public async Task Stopping_cancels_the_current_app_and_skips_the_rest()
    {
        using var stop = new CancellationTokenSource();
        _stop = stop.Token;
        _runner.OnRun = app =>
        {
            if (app.DisplayName == "B")
            {
                stop.Cancel();
            }
        };

        var results = await Run([App("A"), App("B"), App("C")]);

        _runner.Ran.Should().Equal("A", "B");
        results.Select(result => (result.Status, result.Result?.Outcome)).Should().Equal(
            (BatchStatus.Finished, UninstallOutcome.Removed),
            (BatchStatus.Finished, UninstallOutcome.Cancelled),
            (BatchStatus.Skipped, null));
    }

    private sealed class FakeRunner : IUninstallRunner
    {
        public List<string> Ran { get; } = [];

        public Action<InstalledApp>? OnRun { get; set; }

        /// <summary>Apps whose quiet uninstall leaves them installed.</summary>
        public HashSet<string> QuietFails { get; } = [];

        public UninstallCommand? GetCommand(InstalledApp app, bool withWindow = false) => new("uninstall.exe", string.Empty, Quiet: !withWindow);

        public Task<UninstallResult> RunAsync(InstalledApp app, CancellationToken cancellationToken, bool withWindow = false)
        {
            Ran.Add(withWindow ? $"{app.DisplayName} with window" : app.DisplayName);
            OnRun?.Invoke(app);
            var outcome = cancellationToken.IsCancellationRequested ? UninstallOutcome.Cancelled
                : !withWindow && QuietFails.Contains(app.DisplayName) ? UninstallOutcome.NotRemoved
                : UninstallOutcome.Removed;
            return Task.FromResult(new UninstallResult(outcome, GetCommand(app, withWindow)));
        }
    }
}
