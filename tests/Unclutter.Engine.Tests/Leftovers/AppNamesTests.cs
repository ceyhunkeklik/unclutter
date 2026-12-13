using Unclutter.Engine.Leftovers;

namespace Unclutter.Engine.Tests.Leftovers;

public class AppNamesTests
{
    [Theory]
    [InlineData("7-Zip 26.06 (x64)", "7-Zip")]
    [InlineData("Fabrikam Tool v2.1 x64", "Fabrikam Tool")]
    [InlineData("Contoso Suite - en-us", "Contoso Suite")]
    [InlineData("Northwind Studio 2027", "Northwind Studio")]
    [InlineData("Tailspin IDE (User)", "Tailspin IDE")]
    [InlineData("2048", "2048")]
    public void Cleans_versions_and_architectures_from_names(string displayName, string expected)
    {
        AppNames.CleanDisplayName(displayName).Should().Be(expected);
    }

    [Fact]
    public void Knows_the_app_by_its_name_its_name_without_publisher_and_its_install_folder()
    {
        AppNames.For("Contoso Paint 3.0", "Contoso Ltd.", "CPaint").Should().BeEquivalentTo(["contosopaint", "paint", "cpaint"]);
    }

    [Fact]
    public void Ignores_names_that_are_too_short()
    {
        AppNames.For("Go 1.2", null, "X").Should().BeEmpty();
    }

    [Theory]
    [InlineData("Contoso, Inc.", "contoso")]
    [InlineData("Fabrikam Corporation", "fabrikam")]
    [InlineData("", null)]
    public void Normalizes_publishers(string publisher, string? expected)
    {
        AppNames.NormalizedPublisher(publisher).Should().Be(expected);
    }

    [Theory]
    [InlineData("tool21", "tool", true)]
    [InlineData("toolv3", "tool", true)]
    [InlineData("toolbox", "tool", false)]
    [InlineData("tool", "tool", false)]
    public void Recognizes_versioned_names(string name, string appName, bool expected)
    {
        AppNames.IsVersionedName(name, appName).Should().Be(expected);
    }
}
