using Unclutter.Core.Updates;

namespace Unclutter.Engine.Tests.Updates;

public class ReleaseVersionTests
{
    [Theory]
    [InlineData("1.2.0", "1.1.9", true)]
    [InlineData("v1.10.0", "1.9.0", true)]
    [InlineData("2.0.0", "1.99.99", true)]
    [InlineData("1.0.0", "1.0.0-rc.1", true)]
    [InlineData("1.0.0", "1.0.0-rc.1+abc", true)]
    [InlineData("1.1", "1.0.0", true)]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("1.0.0", "1.0.0+abc", false)]
    [InlineData("1.0.0-rc.2", "1.0.0-rc.1", false)]
    [InlineData("1.0.0-rc.1", "1.0.0", false)]
    [InlineData("0.9.0", "1.0.0", false)]
    [InlineData("latest", "1.0.0", false)]
    [InlineData("1.2.0", "", false)]
    public void Tells_whether_a_release_is_newer(string candidate, string current, bool newer) =>
        ReleaseVersion.IsNewer(candidate, current).Should().Be(newer);

    [Theory]
    [InlineData("v1.2.0", "1.2.0")]
    [InlineData("1.0.0-rc.1+0123abc", "1.0.0-rc.1")]
    [InlineData(" 1.0.0 ", "1.0.0")]
    public void Cleans_a_version_for_display(string version, string expected) =>
        ReleaseVersion.Clean(version).Should().Be(expected);
}
