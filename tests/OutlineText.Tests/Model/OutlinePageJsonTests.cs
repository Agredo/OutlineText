using System.Text;
using OutlineText.Geometry;
using OutlineText.Model;
using Xunit;

namespace OutlineText.Tests.Model;

public class OutlinePageJsonTests
{
    private static OutlinePage Load(string json) => OutlinePageJson.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    [Fact]
    public void Places_shared_outlines()
    {
        var page = Load("""
            {
              "width": 100, "height": 50,
              "outlines": { "a": "M0 0 H2 V4 H0 Z" },
              "shapes": [ ["a", 10, 20], ["a", 13, 20, 2] ]
            }
            """);

        Assert.Equal(100, page.Width);
        Assert.Equal(2, page.Shapes.Count);
        Assert.Same(page.Shapes[0].Outline, page.Shapes[1].Outline);
        Assert.Equal(new Rect(13, 20, 4, 8), page.Shapes[1].Bounds);
    }

    [Fact]
    public void Unknown_outline_keys_are_an_error()
    {
        Assert.Throws<FormatException>(() => Load("""{ "width": 1, "height": 1, "outlines": {}, "shapes": [["x", 0, 0]] }"""));
    }
}
