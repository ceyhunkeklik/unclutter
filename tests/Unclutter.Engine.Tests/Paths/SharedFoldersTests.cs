using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Tests.Paths;

public class SharedFoldersTests
{
    public static TheoryData<string> Shared => new()
    {
        @"C:\",
        @"D:\",
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "drivers"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Common Files"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
    };

    [Theory]
    [MemberData(nameof(Shared))]
    public void Treats_system_and_shared_folders_as_shared(string path)
    {
        SharedFolders.IsShared(path).Should().BeTrue();
    }

    [Theory]
    [InlineData(@"D:\Apps\Contoso Editor")]
    [InlineData(@"C:\Program Files\Contoso\Editor")]
    public void Treats_app_folders_as_not_shared(string path)
    {
        SharedFolders.IsShared(path).Should().BeFalse();
    }
}
