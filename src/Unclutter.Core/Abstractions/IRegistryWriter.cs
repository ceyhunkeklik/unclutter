using Unclutter.Core.Leftovers;

namespace Unclutter.Core.Abstractions;

/// <summary>
/// Backs up and removes registry keys, so cleanup can be tested without touching the real registry.
/// </summary>
public interface IRegistryWriter
{
    /// <summary>Writes the key and everything under it to a .reg file that Registry Editor can import, creating its folder if needed.</summary>
    /// <exception cref="CleanupException">The key could not be exported.</exception>
    void Export(RegistryLocation key, string file);

    /// <summary>Removes the key and everything under it.</summary>
    /// <exception cref="CleanupException">The key could not be removed.</exception>
    void DeleteTree(RegistryLocation key);
}
