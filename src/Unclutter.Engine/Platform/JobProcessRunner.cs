using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Platform;

/// <summary>
/// Starts a program inside a job object, so that processes it starts (for example an uninstaller that
/// copies itself to a temporary folder and restarts) are waited for too.
/// </summary>
public sealed class JobProcessRunner : IProcessRunner
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    public async Task<int> RunAsync(string fileName, string arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var job = CreateJobObject(IntPtr.Zero, null);
        if (job.IsInvalid)
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        var startInfo = new ProcessStartInfo(fileName, arguments) { UseShellExecute = false };
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start {fileName}.");

        // If the process cannot join the job, only the process itself is waited for.
        var inJob = AssignProcessToJobObject(job, process.Handle);

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
            while (inJob && GetActiveProcessCount(job) > 0)
            {
                await Task.Delay(PollInterval, timeoutSource.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"{fileName} was still running after {timeout}.");
        }

        return process.ExitCode;
    }

    private static uint GetActiveProcessCount(SafeFileHandle job)
    {
        var size = Marshal.SizeOf<JobObjectBasicAccountingInformation>();
        return QueryInformationJobObject(job, JobObjectBasicAccountingInformationClass, out var info, (uint)size, IntPtr.Zero)
            ? info.ActiveProcesses
            : 0;
    }

    private const int JobObjectBasicAccountingInformationClass = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicAccountingInformation
    {
        public long TotalUserTime;
        public long TotalKernelTime;
        public long ThisPeriodTotalUserTime;
        public long ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount;
        public uint TotalProcesses;
        public uint ActiveProcesses;
        public uint TotalTerminatedProcesses;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateJobObject(IntPtr jobAttributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool QueryInformationJobObject(
        SafeFileHandle job,
        int infoClass,
        out JobObjectBasicAccountingInformation info,
        uint length,
        IntPtr returnLength);
}
