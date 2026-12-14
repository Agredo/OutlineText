using OutlineText.Geometry;
using OutlineText.Model;

namespace OutlineText.Tests;

/// <summary>Pages for the tests: the generated fixtures, and pages of boxes standing in for glyphs.</summary>
internal static class TestPages
{
    public static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public static OutlinePage Fixture(string name) => OutlinePageJson.Load(FixturePath(name + ".json"));

    /// <summary>The text the fixture was set from, one paragraph per block.</summary>
    public static string[] ExpectedBlocks(string name) =>
        File.ReadAllText(FixturePath(name + ".txt")).ReplaceLineEndings("\n").Trim().Split("\n\n");

    public static Outline Box(double width, double height) =>
        Outline.FromSvgPath(FormattableString.Invariant($"M0 0 H{width} V{height} H0 Z"));

    /// <summary>
    /// Sets words as boxes on a baseline: every character a box of the given size, letters 0.2 sizes
    /// apart, words one size apart unless a wider space is given.
    /// </summary>
    public static void Words(OutlinePage page, double x, double baseline, double size, params string[] words) =>
        Spaced(page, x, baseline, size, size, words);

    public static void Spaced(OutlinePage page, double x, double baseline, double size, double space, params string[] words)
    {
        var glyph = Box(size * 0.6, size);

        foreach (var word in words)
        {
            foreach (var _ in word)
            {
                page.Add(glyph, x, baseline - size);
                x += size * 0.8;
            }

            x += space - size * 0.2;
        }
    }
}
