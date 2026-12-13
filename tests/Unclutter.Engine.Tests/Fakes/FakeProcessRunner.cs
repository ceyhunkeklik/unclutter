using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Tests.Fakes;

/// <summary>
/// Records the programs it is asked to run instead of running them.
/// </summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    public List<(string FileName, string Arguments)> Started { get; } = [];

    /// <summary>What happens when a program "runs": return an exit code or throw.</summary>
    public Func<int> Behavior { get; set; } = () => 0;

    /// <summary>Runs while the fake program "runs", for example to remove the app from the registry.</summary>
    public Action? OnRun { get; set; }

    public Task<int> RunAsync(string fileName, string arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Started.Add((fileName, arguments));
        OnRun?.Invoke();
        return Task.FromResult(Behavior());
    }
}
