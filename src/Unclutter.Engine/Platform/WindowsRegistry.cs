using Microsoft.Win32;
using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Platform;

/// <summary>
/// Read-only access to the real Windows registry.
/// </summary>
public sealed class WindowsRegistry : IRegistry
{
    public IRegistryKey? OpenKey(RegistryRoot root, RegistryBitness bitness, string path)
    {
        var hive = root == RegistryRoot.LocalMachine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
        var view = bitness == RegistryBitness.Bit64 ? RegistryView.Registry64 : RegistryView.Registry32;

        using var baseKey = RegistryKey.OpenBaseKey(hive, view);
        var key = baseKey.OpenSubKey(path, writable: false);
        return key is null ? null : new WindowsRegistryKey(key);
    }

    private sealed class WindowsRegistryKey(RegistryKey key) : IRegistryKey
    {
        public IReadOnlyList<string> GetSubKeyNames() => key.GetSubKeyNames();

        public IReadOnlyList<string> GetValueNames() => key.GetValueNames();

        public IRegistryKey? OpenSubKey(string name)
        {
            try
            {
                var subKey = key.OpenSubKey(name, writable: false);
                return subKey is null ? null : new WindowsRegistryKey(subKey);
            }
            catch (System.Security.SecurityException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        public object? GetValue(string name) => key.GetValue(name, null, RegistryValueOptions.None);

        public void Dispose() => key.Dispose();
    }
}
