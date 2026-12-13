using System.Diagnostics;
using Unclutter.Engine.Platform;

namespace Unclutter.Engine.Tests.Uninstall;

/// <summary>
/// Runs harmless built-in commands to check exit codes and waiting for child processes.
/// </summary>
public class JobProcessRunnerTests
{
    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public async Task Returns_the_exit_code()
    {
        var exitCode = await new JobProcessRunner().RunAsync(Cmd, "/c exit 7", TimeSpan.FromSeconds(30), CancellationToken.None);

        exitCode.Should().Be(7);
    }

    [Fact]
    public async Task Waits_for_processes_started_by_the_program()
    {
        var stopwatch = Stopwatch.StartNew();

        // The command exits at once; the child it starts keeps running for about two seconds.
        await new JobProcessRunner().RunAsync(Cmd, "/c start \"\" /b ping -n 3 127.0.0.1", TimeSpan.FromSeconds(30), CancellationToken.None);

        stopwatch.Elapsed.Should().BeGreaterThan(TimeSpan.FromSeconds(1.5));
    }

    [Fact]
    public async Task Times_out()
    {
        var act = () => new JobProcessRunner().RunAsync(Cmd, "/c ping -n 5 127.0.0.1", TimeSpan.FromMilliseconds(300), CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }
}
