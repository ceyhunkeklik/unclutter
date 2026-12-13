namespace Unclutter.Core.Abstractions;

/// <summary>
/// Removes files and folders, normally to the Recycle Bin, so cleanup can be tested without touching real files.
/// </summary>
public interface IRecycleBin
{
    /// <summary>Moves the file or folder to the Recycle Bin. Never deletes it outright without asking the user.</summary>
    /// <exception cref="CleanupException">The item could not be moved.</exception>
    void Recycle(string path);

    /// <summary>Deletes the file or folder for good. Used only when the user turned off the Recycle Bin setting.</summary>
    /// <exception cref="CleanupException">The item could not be deleted.</exception>
    void Delete(string path);
}
