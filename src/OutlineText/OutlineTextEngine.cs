using OutlineText.Geometry;
using OutlineText.Layout;
using OutlineText.Model;
using OutlineText.Recognition;

namespace OutlineText;

/// <summary>Statistics of one run, to judge how well a page was read.</summary>
/// <param name="Glyphs">Shapes taken for glyphs.</param>
/// <param name="DistinctGlyphs">Distinct glyph shapes among them - what really had to be recognised.</param>
/// <param name="Lines">Text lines found.</param>
/// <param name="Sheets">Images handed to the recogniser.</param>
/// <param name="VotingWords">Words whose reading lined up with their glyphs and so could vote.</param>
/// <param name="LabelledShapes">Distinct shapes that got a character by vote.</param>
public sealed record ReadStatistics(int Glyphs, int DistinctGlyphs, int Lines, int Sheets, int VotingWords, int LabelledShapes);

/// <summary>The text of a page together with how it was obtained.</summary>
public sealed record ReadResult(TextPage Page, ReadStatistics Statistics);

/// <summary>
/// Reads the text of a page of outlines. The page is first analysed geometrically - glyphs, lines,
/// words, blocks, reading order - then every line is drawn cleanly onto a sheet for a text recogniser,
/// and finally every distinct glyph shape gets the character the majority of its occurrences was read
/// as. The text that comes out is consistent across the page and carries the position of every word.
/// </summary>
public sealed class OutlineTextEngine
{
    private readonly ITextRecognizer recognizer;
    private readonly LayoutAnalyzer layout;

    public OutlineTextEngine(ITextRecognizer recognizer, LayoutOptions? layoutOptions = null)
    {
        this.recognizer = recognizer;
        layout = new LayoutAnalyzer(layoutOptions ?? new LayoutOptions());
    }

    /// <summary>Reads a page.</summary>
    public async Task<ReadResult> ReadAsync(OutlinePage page, CancellationToken cancellationToken = default)
    {
        var blocks = layout.Analyze(page);
        var lines = blocks.SelectMany(b => b.Lines).ToList();

        var signatures = new Dictionary<int, ulong>();
        ulong SignatureOf(GlyphBox glyph)
        {
            if (!signatures.TryGetValue(glyph.Shape, out var signature))
            {
                signatures[glyph.Shape] = signature = GlyphSignature.Of(page.Shapes[glyph.Shape]);
            }

            return signature;
        }

        var consensus = new ConsensusReader(SignatureOf);
        var sheets = lines.Count == 0 ? [] : LineSheet.Draw(page, lines, recognizer.MaxImageSize);

        foreach (var sheet in sheets)
        {
            var read = await recognizer.RecognizeAsync(sheet.Image, cancellationToken).ConfigureAwait(false);
            consensus.Collect(sheet, read);
        }

        List<TextBlock> textBlocks = [];

        foreach (var block in blocks)
        {
            List<TextLine> textLines = [];

            foreach (var line in block.Lines)
            {
                List<TextWord> words = [];

                foreach (var word in line.Words)
                {
                    var (text, confidence) = consensus.Read(word, line.Size);

                    if (text.Length > 0)
                    {
                        words.Add(new TextWord(text, word.Bounds, [.. word.Glyphs.Select(g => g.Shape)], confidence));
                    }
                }

                if (words.Count > 0)
                {
                    textLines.Add(new TextLine(words, line.Bounds));
                }
            }

            if (textLines.Count > 0)
            {
                textBlocks.Add(new TextBlock(textLines, block.Bounds));
            }
        }

        var glyphCount = lines.Sum(l => l.Glyphs.Count());
        var distinct = lines.SelectMany(l => l.Glyphs).Select(SignatureOf).Distinct().Count();

        var statistics = new ReadStatistics(
            glyphCount,
            distinct,
            lines.Count,
            sheets.Count,
            consensus.VotingWords,
            consensus.LabelledShapes);

        return new ReadResult(new TextPage(page.Width, page.Height, textBlocks), statistics);
    }

    /// <summary>
    /// The layout alone - blocks, lines and words with their positions, but no text. Cheap, needs no
    /// recogniser, and shows what the engine will hand over.
    /// </summary>
    public IReadOnlyList<(Rect Block, IReadOnlyList<(Rect Line, IReadOnlyList<Rect> Words)> Lines)> AnalyzeLayout(OutlinePage page) =>
        [.. layout.Analyze(page).Select(b => (b.Bounds, (IReadOnlyList<(Rect, IReadOnlyList<Rect>)>)[.. b.Lines.Select(l => (l.Bounds, (IReadOnlyList<Rect>)[.. l.Words.Select(w => w.Bounds)]))]))];
}
