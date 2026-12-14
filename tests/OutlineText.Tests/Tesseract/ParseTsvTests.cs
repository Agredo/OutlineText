using OutlineText.Geometry;
using OutlineText.Recognition;
using OutlineText.Tesseract;
using Xunit;

namespace OutlineText.Tests.Tesseract;

public class ParseTsvTests
{
    [Fact]
    public void Reads_the_word_rows()
    {
        const string tsv =
            "level\tpage_num\tblock_num\tpar_num\tline_num\tword_num\tleft\ttop\twidth\theight\tconf\ttext\n" +
            "1\t1\t0\t0\t0\t0\t0\t0\t800\t100\t-1\t\n" +
            "4\t1\t1\t1\t1\t0\t24\t30\t500\t40\t-1\t\n" +
            "5\t1\t1\t1\t1\t1\t24\t30\t120\t40\t96.5\tBrücke\r\n" +
            "5\t1\t1\t1\t1\t2\t160\t31\t80\t39\t42\t„über\n" +
            "5\t1\t1\t1\t1\t3\t260\t31\t10\t39\t95\t \n";

        var words = ParseTsv(tsv);

        Assert.Equal(2, words.Count);
        Assert.Equal("Brücke", words[0].Text);
        Assert.Equal(new Rect(24, 30, 120, 40), words[0].Box);
        Assert.Equal(0.965, words[0].Confidence, 3);
        Assert.Equal("„über", words[1].Text);
    }

    private static IReadOnlyList<RecognizedWord> ParseTsv(string tsv) => TesseractCliRecognizer.ParseTsv(tsv);
}
