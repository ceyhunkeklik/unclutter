namespace Unclutter.Core.Abstractions;

/// <summary>
/// Starts programs and waits for them, so the uninstall flow can be tested without running anything.
/// </summary>
public interface IProcessRunner
{
    /// <summary>
    /// Starts the program and waits until it and every process it started have exited.
    /// Returns the exit code of the program itself.
    /// </summary>
    /// <exception cref="TimeoutException">The processes were still running after <paramref name="timeout"/>.</exception>
    /// <exception cref="OperationCanceledException">Waiting was cancelled. The processes keep running.</exception>
    Task<int> RunAsync(string fileName, string arguments, TimeSpan timeout, CancellationToken cancellationToken);
}
