using OutlineText.Recognition;
using OutlineText.Rendering;
using OutlineText.Tesseract;
using Xunit;
using Xunit.Abstractions;

namespace OutlineText.Tests.EndToEnd;

/// <summary>Reads the generated newspaper pages with Tesseract and compares with the text they were set from.</summary>
public class EndToEndTests(ITestOutputHelper output)
{
    [TesseractFact]
    public Task Reads_a_three_column_page() => ReadsFixture("zeitung", new TesseractCliRecognizer(), 0.002);

    [TesseractFact]
    public Task Reads_justified_four_column_text_with_indents() => ReadsFixture("blocksatz", new TesseractCliRecognizer(), 0.002);

    [TesseractFact]
    public Task Outvotes_a_recogniser_that_misreads_every_eighth_word() =>
        ReadsFixture("zeitung", new Garbling(new TesseractCliRecognizer(), every: 8), 0.005);

    private async Task ReadsFixture(string fixture, ITextRecognizer recognizer, double maxErrorRate)
    {
        var expected = string.Join("\n\n", TestPages.ExpectedBlocks(fixture));

        var result = await new OutlineTextEngine(recognizer).ReadAsync(TestPages.Fixture(fixture));
        var actual = result.Page.Text;

        var errorRate = (double)Distance(expected, actual) / expected.Length;
        output.WriteLine($"{result.Statistics} · error rate {errorRate:P2}");
        output.WriteLine(actual);

        Assert.True(errorRate <= maxErrorRate, $"Character error rate {errorRate:P2} is above {maxErrorRate:P2}.");
        Assert.Equal(result.Statistics.DistinctGlyphs, result.Statistics.LabelledShapes);
    }

    /// <summary>Levenshtein distance, two rows at a time.</summary>
    private static int Distance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        var current = new int[b.Length + 1];

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;

            for (var j = 1; j <= b.Length; j++)
            {
                var substitution = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j], current[j - 1]) + 1);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    /// <summary>Changes one letter in every n-th word a recogniser reads - noise the votes must outweigh.</summary>
    private sealed class Garbling(ITextRecognizer inner, int every) : ITextRecognizer
    {
        private int count;

        public async Task<IReadOnlyList<RecognizedWord>> RecognizeAsync(GrayImage image, CancellationToken cancellationToken = default)
        {
            var words = await inner.RecognizeAsync(image, cancellationToken);

            return [.. words.Select(word => ++count % every == 0 && word.Text.Length > 1
                ? word with { Text = "x" + word.Text[1..] }
                : word)];
        }
    }
}
