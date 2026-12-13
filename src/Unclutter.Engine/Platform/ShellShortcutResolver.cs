using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Platform;

/// <summary>
/// Reads .lnk files with the Windows shell, including advertised shortcuts created by MSI packages.
/// </summary>
public sealed class ShellShortcutResolver : IShortcutResolver
{
    private const int MaxPath = 32767;
    private const int GuidLength = 39;

    public ShortcutTarget? Resolve(string shortcutPath)
    {
        var productCode = GetMsiProductCode(shortcutPath);
        var targetPath = GetTargetPath(shortcutPath);

        return targetPath is null && productCode is null ? null : new ShortcutTarget(targetPath, productCode);
    }

    private static string? GetTargetPath(string shortcutPath)
    {
        object? link = null;
        try
        {
            link = new ShellLink();
            ((IPersistFile)link).Load(shortcutPath, 0);

            var buffer = new StringBuilder(MaxPath);
            ((IShellLinkW)link).GetPath(buffer, buffer.Capacity, IntPtr.Zero, 0);
            var target = buffer.ToString();
            return string.IsNullOrWhiteSpace(target) ? null : target;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or FileNotFoundException or ArgumentException)
        {
            return null;
        }
        finally
        {
            if (link is not null)
            {
                Marshal.ReleaseComObject(link);
            }
        }
    }

    private static string? GetMsiProductCode(string shortcutPath)
    {
        var productCode = new StringBuilder(GuidLength);
        return MsiGetShortcutTarget(shortcutPath, productCode, null, null) == 0 && productCode.Length > 0
            ? productCode.ToString().ToUpperInvariant()
            : null;
    }

    [DllImport("msi.dll", CharSet = CharSet.Unicode, EntryPoint = "MsiGetShortcutTargetW")]
    private static extern uint MsiGetShortcutTarget(
        string szShortcutPath,
        StringBuilder? szProductCode,
        StringBuilder? szFeatureId,
        StringBuilder? szComponentCode);

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
    }
}
