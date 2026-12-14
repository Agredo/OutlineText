using OutlineText.Geometry;
using Xunit;

namespace OutlineText.Tests.Geometry;

public class SvgPathParserTests
{
    [Fact]
    public void Reads_absolute_lines()
    {
        var outline = Outline.FromSvgPath("M0 0 H10 V5 H0 Z");

        Assert.Equal(new Rect(0, 0, 10, 5), outline.Bounds);
        Assert.Equal(5, outline.SegmentCount);
    }

    [Fact]
    public void Reads_relative_commands_and_compact_numbers()
    {
        // m1,1 · l10,-0 → (11,1) · 0,1e1 → (11,11) · -10.5,.5 → (0.5,11.5)
        var outline = Outline.FromSvgPath("m1,1l10-0 0 1e1-10.5.5z");

        Assert.Equal(0.5, outline.Bounds.Left);
        Assert.Equal(1, outline.Bounds.Top);
        Assert.Equal(11, outline.Bounds.Right);
        Assert.Equal(11.5, outline.Bounds.Bottom, 6);
    }

    [Fact]
    public void Reads_curves_including_shorthands()
    {
        var outline = Outline.FromSvgPath("M0 0 C0 10 10 10 10 0 S20 -10 20 0 Q25 5 30 0 T40 0 Z");

        Assert.Equal(40, outline.Bounds.Right);
        Assert.Equal(-10, outline.Bounds.Top);
        Assert.Equal(10, outline.Bounds.Bottom);
    }

    [Fact]
    public void Empty_data_is_an_empty_outline()
    {
        Assert.True(Outline.FromSvgPath("   ").IsEmpty);
    }
}
