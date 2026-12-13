using Unclutter.Engine.Paths;

namespace Unclutter.Engine.Tests.Paths;

public class PathUtilTests
{
    [Theory]
    [InlineData(@"C:\Apps\Tool\", @"C:\Apps\Tool")]
    [InlineData("\"C:\\Apps\\Tool\"", @"C:\Apps\Tool")]
    [InlineData(@"C:\", @"C:\")]
    [InlineData(@"C:\Apps\..\Tool", @"C:\Tool")]
    public void Normalizes_paths(string path, string expected)
    {
        PathUtil.Normalize(path).Should().Be(expected);
    }

    [Theory]
    [InlineData(@"C:\Apps\Tool\a.exe", @"C:\Apps\Tool", true)]
    [InlineData(@"C:\apps\tool", @"C:\Apps\Tool\", true)]
    [InlineData(@"C:\Apps\Toolbox\a.exe", @"C:\Apps\Tool", false)]
    [InlineData(@"C:\Apps", @"C:\Apps\Tool", false)]
    [InlineData(@"C:\Apps\a.exe", @"C:\", true)]
    public void Checks_whether_a_path_is_inside_a_folder(string path, string folder, bool expected)
    {
        PathUtil.IsSameOrUnder(path, folder).Should().Be(expected);
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\Tool\\uninstall.exe\" /S", @"C:\Program Files\Tool\uninstall.exe")]
    [InlineData(@"C:\Program Files\Tool\uninstall.exe /S", @"C:\Program Files\Tool\uninstall.exe")]
    [InlineData(@"C:\Tools\unins000.exe", @"C:\Tools\unins000.exe")]
    [InlineData("MsiExec.exe /X{12345678-ABCD-4ABC-8ABC-1234567890AB}", null)]
    [InlineData("   ", null)]
    public void Extracts_the_program_from_a_command_line(string commandLine, string? expected)
    {
        PathUtil.GetProgramPath(commandLine).Should().Be(expected);
    }
}
