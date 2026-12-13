using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Platform;

/// <summary>
/// The real file system, read only.
/// </summary>
public sealed class WindowsFileSystem : IFileSystem
{
    // Never follow junctions or symbolic links: they lead to folders that belong elsewhere.
    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public IEnumerable<string> GetDirectories(string path) =>
        Directory.Exists(path) ? Directory.EnumerateDirectories(path, "*", Options) : [];

    public IEnumerable<string> GetFiles(string path) =>
        Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", Options) : [];

    public bool IsEmptyFolder(string path)
    {
        try
        {
            // Hidden and system entries count too, and an unreadable folder is never called empty.
            return Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    public byte[] ReadStart(string path, int maxBytes)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[(int)Math.Min(maxBytes, stream.Length)];
            stream.ReadExactly(buffer);
            return buffer;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return [];
        }
    }

    public long GetFileSize(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
