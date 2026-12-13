using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Unclutter.Core.Processes;

namespace Unclutter.Engine.Platform;

/// <summary>
/// The real running processes.
/// </summary>
public sealed class SystemProcesses : IRunningProcesses
{
    private const uint QueryLimitedInformation = 0x1000;

    public IReadOnlyList<RunningProcess> GetProcesses()
    {
        var result = new List<RunningProcess>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (GetPath(process.Id) is { } path)
                {
                    result.Add(new RunningProcess(process.Id, process.ProcessName, path));
                }
            }
        }

        return result;
    }

    public void RequestClose(RunningProcess process)
    {
        using var running = Open(process);
        running?.CloseMainWindow();
    }

    public void Kill(RunningProcess process)
    {
        using var running = Open(process);
        running?.Kill(entireProcessTree: true);
    }

    /// <summary>The process, if it is still the same program; null when it has exited.</summary>
    private static Process? Open(RunningProcess process)
    {
        try
        {
            var running = Process.GetProcessById(process.Id);
            if (string.Equals(GetPath(process.Id), process.Path, StringComparison.OrdinalIgnoreCase))
            {
                return running;
            }

            running.Dispose();
        }
        catch (ArgumentException)
        {
            // The process has exited.
        }

        return null;
    }

    private static string? GetPath(int processId)
    {
        using var handle = OpenProcess(QueryLimitedInformation, false, processId);
        if (handle.IsInvalid)
        {
            return null;
        }

        var buffer = new StringBuilder(1024);
        var size = buffer.Capacity;
        return QueryFullProcessImageName(handle, 0, buffer, ref size) ? buffer.ToString(0, size) : null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, int flags, StringBuilder name, ref int size);
}
