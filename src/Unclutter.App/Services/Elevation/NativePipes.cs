using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Unclutter.App.Services.Elevation;

/// <summary>Finds which process is on the other end of a named pipe.</summary>
internal static class NativePipes
{
    public static int? ClientProcessId(SafePipeHandle pipe) =>
        GetNamedPipeClientProcessId(pipe, out var id) ? (int)id : null;

    public static int? ServerProcessId(SafePipeHandle pipe) =>
        GetNamedPipeServerProcessId(pipe, out var id) ? (int)id : null;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint clientProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverProcessId);
}
