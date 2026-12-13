namespace Unclutter.Core.Processes;

/// <summary>A running process and the program it runs.</summary>
public sealed record RunningProcess(int Id, string Name, string Path);

/// <summary>
/// Lists and stops running processes, so the closing logic can be tested without touching real processes.
/// </summary>
public interface IRunningProcesses
{
    /// <summary>Processes whose program path can be read. Others (system and protected processes) are left out.</summary>
    IReadOnlyList<RunningProcess> GetProcesses();

    /// <summary>Asks the process to close its main window, as if the user clicked its close button.</summary>
    void RequestClose(RunningProcess process);

    /// <summary>Ends the process and every process it started. Unsaved work is lost.</summary>
    void Kill(RunningProcess process);
}
