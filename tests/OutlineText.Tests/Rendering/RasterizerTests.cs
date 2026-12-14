using OutlineText.Geometry;
using OutlineText.Rendering;
using Xunit;

namespace OutlineText.Tests.Rendering;

public class RasterizerTests
{
    private const string Ring = "M0 0 H10 V10 H0 Z M3 3 H7 V7 H3 Z";

    [Fact]
    public void Fills_inside_and_leaves_outside_white()
    {
        var image = new GrayImage(20, 20);

        Rasterizer.Fill(image, Outline.FromSvgPath("M0 0 H10 V10 H0 Z"), 0, 0, 1);

        Assert.Equal(0, image[5, 5]);
        Assert.Equal(255, image[15, 15]);
    }

    [Fact]
    public void Scales_and_moves_the_outline()
    {
        var image = new GrayImage(40, 40);

        Rasterizer.Fill(image, Outline.FromSvgPath("M0 0 H10 V10 H0 Z"), 10, 10, 2);

        Assert.Equal(255, image[5, 5]);
        Assert.Equal(0, image[20, 20]);
        Assert.Equal(0, image[29, 29]);
        Assert.Equal(255, image[35, 35]);
    }

    [Fact]
    public void Edge_pixels_are_partly_covered()
    {
        var image = new GrayImage(10, 10);

        Rasterizer.Fill(image, Outline.FromSvgPath("M0 0 H2.5 V10 H0 Z"), 0, 0, 1);

        Assert.InRange(image[2, 5], 64, 192);
    }

    [Fact]
    public void Even_odd_leaves_the_hole_of_a_ring_open()
    {
        var image = new GrayImage(10, 10);

        Rasterizer.Fill(image, Outline.FromSvgPath(Ring, FillRule.EvenOdd), 0, 0, 1);

        Assert.Equal(255, image[5, 5]);
        Assert.Equal(0, image[1, 1]);
    }

    [Fact]
    public void Non_zero_fills_a_ring_drawn_the_same_way_round()
    {
        var image = new GrayImage(10, 10);

        Rasterizer.Fill(image, Outline.FromSvgPath(Ring, FillRule.NonZero), 0, 0, 1);

        Assert.Equal(0, image[5, 5]);
    }
}
