using System.Globalization;
using Unclutter.Core.Formatting;

namespace Unclutter.Engine.Tests.Formatting;

public class ByteSizeTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(10 * 1024 * 1024 + 300 * 1024, "10 MB")]
    [InlineData(3L * 1024 * 1024 * 1024 / 2, "1.5 GB")]
    public void Formats_bytes_with_the_largest_fitting_unit(long bytes, string expected)
    {
        ByteSize.Format(bytes, CultureInfo.InvariantCulture).Should().Be(expected);
    }

    [Fact]
    public void Uses_the_given_culture()
    {
        ByteSize.Format(1536, CultureInfo.GetCultureInfo("tr-TR")).Should().Be("1,5 KB");
    }

    [Fact]
    public void Rejects_negative_sizes()
    {
        var act = () => ByteSize.Format(-1, CultureInfo.InvariantCulture);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
