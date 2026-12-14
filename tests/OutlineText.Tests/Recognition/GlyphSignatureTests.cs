using OutlineText.Geometry;
using OutlineText.Model;
using OutlineText.Recognition;
using Xunit;

namespace OutlineText.Tests.Recognition;

public class GlyphSignatureTests
{
    private const string Letter = "M0 0 L4 0 L4 6 C4 8 0 8 0 6 Z";

    [Fact]
    public void The_same_shape_anywhere_on_the_page_is_the_same_glyph()
    {
        var outline = Outline.FromSvgPath(Letter);
        var copy = Outline.FromSvgPath("M100 50 L104 50 L104 56 C104 58 100 58 100 56 Z");

        var here = GlyphSignature.Of(new PlacedOutline(outline, 10, 10));
        var there = GlyphSignature.Of(new PlacedOutline(outline, 300, 700));
        var separate = GlyphSignature.Of(new PlacedOutline(copy, 0, 0));

        Assert.Equal(here, there);
        Assert.Equal(here, separate);
    }

    [Fact]
    public void Size_and_shape_tell_glyphs_apart()
    {
        var outline = Outline.FromSvgPath(Letter);
        var signature = GlyphSignature.Of(new PlacedOutline(outline, 0, 0));

        Assert.NotEqual(signature, GlyphSignature.Of(new PlacedOutline(outline, 0, 0, 1.5)));
        Assert.NotEqual(signature, GlyphSignature.Of(new PlacedOutline(Outline.FromSvgPath("M0 0 L4 0 L4 6 C4 9 0 9 0 6 Z"), 0, 0)));
    }
}
