using OutlineText.Model;
using Xunit;

namespace OutlineText.Tests.Model;

public class TextJoinerTests
{
    [Theory]
    [InlineData("Der Bürger-|meister kommt", "Der Bürgermeister kommt")]
    [InlineData("Die neue Fußgänger-|und Radbrücke", "Die neue Fußgänger- und Radbrücke")]
    [InlineData("Ein- oder|Ausfahrt", "Ein- oder Ausfahrt")]
    [InlineData("per E-|Mail", "per E- Mail")]
    [InlineData("Nord-|Süd-Achse", "Nord- Süd-Achse")]
    [InlineData("zwei|Zeilen", "zwei Zeilen")]
    [InlineData("Seite 12-|13", "Seite 12- 13")]
    public void Joins_lines(string lines, string expected)
    {
        Assert.Equal(expected, TextJoiner.JoinLines(lines.Split('|')));
    }

    [Fact]
    public void Blocks_and_pages_join_their_parts()
    {
        var word = static (string text) => new TextWord(text, default, [], 1);
        var block = new TextBlock(
            [new TextLine([word("Ober-")], default), new TextLine([word("bürgermeisterin"), word("spricht")], default)],
            default);
        var page = new TextPage(100, 100, [block, block]);

        Assert.Equal("Oberbürgermeisterin spricht", block.Text);
        Assert.Equal("Oberbürgermeisterin spricht\n\nOberbürgermeisterin spricht", page.Text);
        Assert.Equal(6, page.Words.Count());
    }
}
