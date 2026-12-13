namespace Unclutter.Core.Abstractions;

/// <summary>
/// Read access to the file system, so engine code can be tested against an in-memory file system.
/// </summary>
public interface IFileSystem
{
    bool FileExists(string path);

    bool DirectoryExists(string path);

    /// <summary>Subfolders of a folder, skipping links (junctions and symbolic links) and folders that cannot be read.</summary>
    IEnumerable<string> GetDirectories(string path);

    /// <summary>Files in a folder, skipping links and files that cannot be read.</summary>
    IEnumerable<string> GetFiles(string path);

    long GetFileSize(string path);

    /// <summary>True only when the folder could be read and holds no files or folders at all.</summary>
    bool IsEmptyFolder(string path);

    /// <summary>The first bytes of a file, at most <paramref name="maxBytes"/>; empty when it cannot be read.</summary>
    byte[] ReadStart(string path, int maxBytes);
}
