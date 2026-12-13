using Unclutter.Core.Apps;
using Unclutter.Core.Uninstall;
using Unclutter.Engine.Uninstall;

namespace Unclutter.Engine.Tests.Uninstall;

public class UninstallCommandBuilderTests
{
    private static UninstallCommand? Build(string? uninstallString, string? productCode = null) =>
        UninstallCommandBuilder.Build(new InstalledApp
        {
            Id = "app", KeyName = "app", DisplayName = "App", UninstallString = uninstallString, ProductCode = productCode,
        });

    [Fact]
    public void Removes_msi_apps_by_product_code()
    {
        Build("MsiExec.exe /I{12345678-ABCD-4ABC-8ABC-1234567890AB}", "{12345678-ABCD-4ABC-8ABC-1234567890AB}")
            .Should().Be(new UninstallCommand("msiexec.exe", "/x {12345678-ABCD-4ABC-8ABC-1234567890AB}"));
    }

    [Fact]
    public void Turns_an_msi_install_switch_into_a_remove_switch()
    {
        Build("MsiExec.exe /I{12345678-ABCD-4ABC-8ABC-1234567890AB} /qb")
            .Should().Be(new UninstallCommand("MsiExec.exe", "/X{12345678-ABCD-4ABC-8ABC-1234567890AB} /qb"));
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\Tool\\uninstall.exe\"", @"C:\Program Files\Tool\uninstall.exe", "")]
    [InlineData("\"C:\\Program Files\\Tool\\uninstall.exe\" /S --force", @"C:\Program Files\Tool\uninstall.exe", "/S --force")]
    [InlineData(@"C:\Program Files\Tool\uninstall.exe /S", @"C:\Program Files\Tool\uninstall.exe", "/S")]
    [InlineData(@"C:\Tools\unins000.exe", @"C:\Tools\unins000.exe", "")]
    [InlineData(@"rundll32.exe C:\Tools\setup.dll,Uninstall", "rundll32.exe", @"C:\Tools\setup.dll,Uninstall")]
    public void Splits_the_uninstall_string_into_program_and_arguments(string uninstallString, string program, string arguments)
    {
        Build(uninstallString).Should().Be(new UninstallCommand(program, arguments));
    }

    [Fact]
    public void Expands_environment_variables()
    {
        var command = Build("\"%SystemRoot%\\uninstall.exe\" /S");

        command!.FileName.Should().Be(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot")!, "uninstall.exe"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Returns_nothing_without_an_uninstall_string(string? uninstallString)
    {
        Build(uninstallString).Should().BeNull();
    }
}
