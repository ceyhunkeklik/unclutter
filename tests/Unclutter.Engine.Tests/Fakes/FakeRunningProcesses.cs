using Unclutter.Core.Processes;

namespace Unclutter.Engine.Tests.Fakes;

/// <summary>
/// Pretend processes. Processes exit when asked to close, unless they are marked stubborn.
/// </summary>
public sealed class FakeRunningProcesses : IRunningProcesses
{
    private readonly List<RunningProcess> _running = [];
    private readonly HashSet<int> _stubborn = [];

    public List<string> Log { get; } = [];

    public RunningProcess Start(int id, string path, bool stubborn = false)
    {
        var process = new RunningProcess(id, Path.GetFileNameWithoutExtension(path), path);
        _running.Add(process);
        if (stubborn)
        {
            _stubborn.Add(id);
        }

        return process;
    }

    public IReadOnlyList<RunningProcess> GetProcesses() => [.. _running];

    public void RequestClose(RunningProcess process)
    {
        Log.Add($"close {process.Id}");
        if (!_stubborn.Contains(process.Id))
        {
            _running.Remove(process);
        }
    }

    public void Kill(RunningProcess process)
    {
        Log.Add($"kill {process.Id}");
        _running.Remove(process);
    }
}
