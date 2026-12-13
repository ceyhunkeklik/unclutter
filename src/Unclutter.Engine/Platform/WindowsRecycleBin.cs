using System.Runtime.InteropServices;
using Unclutter.Core.Abstractions;
using Unclutter.Core.Cleanup;

namespace Unclutter.Engine.Platform;

/// <summary>
/// Moves files and folders to the Recycle Bin with the shell. When an item cannot be recycled (for example
/// it is too large for the Recycle Bin), Windows asks the user before deleting it for good. Deleting for
/// good without the Recycle Bin happens only when the user turned that setting off.
/// </summary>
public sealed class WindowsRecycleBin : IRecycleBin
{
    private const uint DeleteFunction = 3;
    private const ushort Silent = 0x0004;
    private const ushort NoConfirmation = 0x0010;
    private const ushort AllowUndo = 0x0040;
    private const ushort NoErrorUi = 0x0400;
    private const ushort WantNukeWarning = 0x4000;

    private const int ErrorAccessDenied = 5;
    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;
    private const int DeAccessDeniedSource = 0x78;

    public void Recycle(string path) => Remove(path, (ushort)(AllowUndo | NoConfirmation | Silent | NoErrorUi | WantNukeWarning));

    public void Delete(string path) => Remove(path, (ushort)(NoConfirmation | Silent | NoErrorUi));

    private static void Remove(string path, ushort flags)
    {
        var operation = new ShellFileOperation
        {
            Function = DeleteFunction,
            From = path + '\0',
            Flags = flags,
        };

        var error = SHFileOperation(ref operation);
        if (operation.AnyOperationsAborted)
        {
            throw new CleanupException(CleanupFailure.Other, "Cancelled.");
        }

        if (error == 0 && !File.Exists(path) && !Directory.Exists(path))
        {
            return;
        }

        if (FindLockedFiles(path) is { Count: > 0 } locked)
        {
            throw new CleanupException(CleanupFailure.InUse, string.Join(", ", locked));
        }

        var reason = error is ErrorAccessDenied or DeAccessDeniedSource ? CleanupFailure.AccessDenied : CleanupFailure.Other;
        throw new CleanupException(reason, $"The shell returned error {error}.");
    }

    /// <summary>Files under the path that another program has open, found by trying to open each one for reading only.</summary>
    private static List<string> FindLockedFiles(string path)
    {
        var files = File.Exists(path)
            ? [path]
            : Directory.Exists(path)
                ? Directory.EnumerateFiles(path, "*", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint,
                })
                : [];

        var locked = new List<string>();
        foreach (var file in files.Take(5000))
        {
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);
            }
            catch (IOException ex) when ((ex.HResult & 0xFFFF) is ErrorSharingViolation or ErrorLockViolation)
            {
                locked.Add(Path.GetFileName(file));
                if (locked.Count == 5)
                {
                    break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Not readable; not known to be in use.
            }
        }

        return locked;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileOperation
    {
        public IntPtr Window;
        public uint Function;
        public string From;
        public string? To;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool AnyOperationsAborted;
        public IntPtr NameMappings;
        public string? ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShellFileOperation operation);
}
