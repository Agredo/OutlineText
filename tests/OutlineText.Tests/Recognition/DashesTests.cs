using OutlineText.Recognition;
using Xunit;

namespace OutlineText.Tests.Recognition;

public class DashesTests
{
    [Theory]
    [InlineData("—", 2.0, "-")]
    [InlineData("-", 4.5, "–")]
    [InlineData("–", 9.0, "—")]
    [InlineData("a", 9.0, "a")]
    public void Names_a_dash_by_its_length(string read, double width, string expected)
    {
        // Line size 6: the typical glyph height of 9 to 10 pt text.
        Assert.Equal(expected, Dashes.Correct(read, width, 6));
    }
}
