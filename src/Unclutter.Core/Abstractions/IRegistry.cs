namespace Unclutter.Core.Abstractions;

/// <summary>Top-level registry hives Unclutter reads from.</summary>
public enum RegistryRoot
{
    LocalMachine,
    CurrentUser,
}

/// <summary>Which registry view to open on 64-bit Windows.</summary>
public enum RegistryBitness
{
    Bit64,
    Bit32,
}

/// <summary>
/// Read access to the Windows registry, so engine code can be tested against an in-memory registry.
/// </summary>
public interface IRegistry
{
    /// <summary>Opens a key for reading, or returns null when it does not exist.</summary>
    IRegistryKey? OpenKey(RegistryRoot root, RegistryBitness bitness, string path);
}

/// <summary>An open registry key.</summary>
public interface IRegistryKey : IDisposable
{
    IReadOnlyList<string> GetSubKeyNames();

    /// <summary>The names of the key's values; the default value is listed as an empty name.</summary>
    IReadOnlyList<string> GetValueNames();

    /// <summary>Opens a subkey for reading, or returns null when it does not exist.</summary>
    IRegistryKey? OpenSubKey(string name);

    /// <summary>Returns the value with the given name, or null when it does not exist.</summary>
    object? GetValue(string name);
}
