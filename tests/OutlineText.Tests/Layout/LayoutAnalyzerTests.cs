using OutlineText.Layout;
using OutlineText.Model;
using Xunit;

namespace OutlineText.Tests.Layout;

public class LayoutAnalyzerTests
{
    private static IReadOnlyList<LayoutBlock> Analyze(OutlinePage page) => new LayoutAnalyzer(new LayoutOptions()).Analyze(page);

    private static int[] WordsPerLine(LayoutBlock block) => [.. block.Lines.Select(l => l.Words.Count)];

    [Fact]
    public void Groups_glyphs_into_words_and_lines()
    {
        var page = new OutlinePage(200, 100);
        TestPages.Words(page, 10, 20, 5, "eins", "zwei", "drei");
        TestPages.Words(page, 10, 27, 5, "vier", "fuenf");

        var block = Assert.Single(Analyze(page));

        Assert.Equal([3, 2], WordsPerLine(block));
        Assert.Equal(4, block.Lines[0].Words[0].Glyphs.Count);
    }

    [Fact]
    public void Reads_columns_one_after_the_other_even_when_their_paragraphs_line_up()
    {
        var page = new OutlinePage(300, 200);

        // Five words of four letters fill 100 units: columns of 100 with a gutter of 10.
        foreach (var x in new[] { 10.0, 120.0 })
        {
            // Two paragraphs per column, the paragraph gap at the same height in both.
            TestPages.Words(page, x, 20, 5, "aaaa", "bbbb", "cccc", "dddd", "eeee");
            TestPages.Words(page, x, 27, 5, "ffff", "gggg");
            TestPages.Words(page, x, 45, 5, "hhhh", "iiii", "jjjj", "kkkk", "llll");
            TestPages.Words(page, x, 52, 5, "mmm");
        }

        var blocks = Analyze(page);

        Assert.Equal(4, blocks.Count);
        Assert.Equal([10.0, 10.0, 120.0, 120.0], blocks.Select(b => Math.Round(b.Bounds.Left)));
        Assert.True(blocks[0].Bounds.Top < blocks[1].Bounds.Top);
    }

    [Fact]
    public void A_headline_across_the_columns_comes_first()
    {
        var page = new OutlinePage(300, 200);
        TestPages.Words(page, 10, 20, 12, "Grosse", "Zeile", "oben");

        foreach (var x in new[] { 10.0, 120.0 })
        {
            TestPages.Words(page, x, 40, 5, "aaaa", "bbbb", "cccc", "dddd", "eeee");
            TestPages.Words(page, x, 47, 5, "ffff", "gggg", "hhhh", "iiii", "jjjj");
            TestPages.Words(page, x, 54, 5, "kkkk", "llll");
        }

        var blocks = Analyze(page);

        Assert.Equal(3, blocks.Count);
        Assert.Equal([3], WordsPerLine(blocks[0]));
        Assert.True(blocks[1].Bounds.Right < blocks[2].Bounds.Left);
    }

    [Fact]
    public void A_wide_word_space_is_no_column_gutter()
    {
        var page = new OutlinePage(300, 200);

        // Justified lines: the stretched spaces sit in different places on every line.
        TestPages.Spaced(page, 10, 20, 5, 14, "aaaaaaaa", "bb", "cccccc");
        TestPages.Spaced(page, 10, 27, 5, 6, "dd", "eeeeee", "ffff", "ggg", "hh");
        TestPages.Spaced(page, 10, 34, 5, 9, "iiii", "jjjjjjj", "kkkk", "l");
        TestPages.Spaced(page, 10, 41, 5, 5, "mmmmm", "nnnnnnnnn", "oo");

        var block = Assert.Single(Analyze(page));

        Assert.Equal([3, 5, 4, 3], WordsPerLine(block));
    }

    [Fact]
    public void A_gutter_narrower_than_a_word_space_still_parts_aligned_columns()
    {
        var page = new OutlinePage(300, 200);

        for (var line = 0; line < 6; line++)
        {
            var baseline = 20 + line * 7;
            TestPages.Spaced(page, 10, baseline, 5, 5 + line % 3 * 4, "aaa", "bbbb", "c");
            TestPages.Words(page, 80, baseline, 5, line % 2 == 0 ? ["dd", "eeee"] : ["fffff", "g", "hh"]);
        }

        var blocks = Analyze(page);

        Assert.Equal(2, blocks.Count);
        Assert.All(blocks[0].Lines, l => Assert.Equal(3, l.Words.Count));
        Assert.Equal(80, Math.Round(blocks[1].Bounds.Left));
    }

    [Fact]
    public void Pictures_and_rules_are_not_glyphs()
    {
        var page = new OutlinePage(300, 300);
        TestPages.Words(page, 10, 20, 5, "aaaa", "bbbb");
        page.Add(TestPages.Box(200, 0.5), 10, 30);
        page.Add(TestPages.Box(150, 150), 10, 40);

        var block = Assert.Single(Analyze(page));

        Assert.Equal(8, block.Lines.Sum(l => l.Glyphs.Count()));
    }

    [Theory]
    [InlineData("zeitung")]
    [InlineData("blocksatz")]
    public void Fixture_blocks_hold_the_paragraphs_in_reading_order(string fixture)
    {
        var blocks = Analyze(TestPages.Fixture(fixture));
        var expected = TestPages.ExpectedBlocks(fixture);

        Assert.Equal(expected.Length, blocks.Count);

        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Split(' ').Length, blocks[i].Lines.Sum(l => l.Words.Count));
        }
    }
}
