using OutlineText.Geometry;
using OutlineText.Model;

namespace OutlineText.Layout;

/// <summary>A glyph as the layout analysis sees it: its place on the page and the shape it came from.</summary>
internal readonly record struct GlyphBox(int Shape, Rect Bounds);

/// <summary>A word: glyphs left to right.</summary>
internal sealed record LayoutWord(IReadOnlyList<GlyphBox> Glyphs, Rect Bounds);

/// <summary>A line: words left to right, with the size its glyphs are typically drawn at.</summary>
internal sealed record LayoutLine(IReadOnlyList<LayoutWord> Words, Rect Bounds, double Size)
{
    public IEnumerable<GlyphBox> Glyphs => Words.SelectMany(w => w.Glyphs);
}

/// <summary>A block: lines top to bottom.</summary>
internal sealed record LayoutBlock(IReadOnlyList<LayoutLine> Lines, Rect Bounds);

/// <summary>
/// Turns a page of shapes into blocks, lines and words, in reading order - purely from geometry, before
/// anything is read. Glyph sizes set every threshold, so body text and headlines are handled alike.
/// </summary>
internal sealed class LayoutAnalyzer(LayoutOptions options)
{
    public IReadOnlyList<LayoutBlock> Analyze(OutlinePage page)
    {
        var glyphs = SelectGlyphs(page);
        var lines = BuildLines(glyphs);
        var blocks = BuildBlocks(lines);

        return OrderForReading(blocks);
    }

    /// <summary>Shapes that look like glyphs: neither pictures nor rules.</summary>
    internal List<GlyphBox> SelectGlyphs(OutlinePage page)
    {
        var heights = page.Shapes.Select(s => s.Bounds.Height).Where(h => h > 0).Order().ToList();

        if (heights.Count == 0)
        {
            return [];
        }

        var typical = heights[heights.Count / 2];

        List<GlyphBox> glyphs = [];

        for (var i = 0; i < page.Shapes.Count; i++)
        {
            var bounds = page.Shapes[i].Bounds;

            if (bounds.IsEmpty
                || bounds.Height > typical * options.MaxGlyphHeight
                || bounds.Width > bounds.Height * options.MaxGlyphAspect && bounds.Width > typical * 2)
            {
                continue;
            }

            glyphs.Add(new GlyphBox(i, bounds));
        }

        return glyphs;
    }

    /// <summary>
    /// Chains glyphs into lines, left to right, then cuts the lines at column gutters. A glyph continues
    /// the line it overlaps vertically, at a size that fits the line - so a headline never swallows the
    /// body text beside it - and at a gap no wider than a stretched word space.
    /// </summary>
    internal List<LayoutLine> BuildLines(IReadOnlyList<GlyphBox> glyphs) =>
        [.. SplitAtGutters(ChainLines(glyphs)).Select(l => l.ToLine(options.WordGap))];

    private List<OpenLine> ChainLines(IReadOnlyList<GlyphBox> glyphs)
    {
        List<OpenLine> open = [];
        List<OpenLine> all = [];

        foreach (var glyph in glyphs.OrderBy(g => g.Bounds.Left).ThenBy(g => g.Bounds.Top))
        {
            OpenLine? best = null;
            var bestScore = double.MaxValue;

            for (var i = open.Count - 1; i >= 0; i--)
            {
                var line = open[i];
                var size = line.Size;
                var gap = glyph.Bounds.Left - line.Right;

                // A line nothing can reach any more is done.
                if (gap > size * options.MaxSpreadGap)
                {
                    open.RemoveAt(i);
                    continue;
                }

                if (gap < -size * 0.5)
                {
                    continue;
                }

                if (!line.Fits(glyph.Bounds, options.MinLineOverlap))
                {
                    continue;
                }

                var score = Math.Max(gap, 0) / size + Math.Abs(glyph.Bounds.CenterY - line.CenterY) / size;

                if (score < bestScore)
                {
                    best = line;
                    bestScore = score;
                }
            }

            if (best is null)
            {
                best = new OpenLine();
                open.Add(best);
                all.Add(best);
            }

            best.Add(glyph);
        }

        return all;
    }

    /// <summary>
    /// Cuts lines at the wide gaps that are column gutters rather than stretched word spaces. What
    /// gives a gutter away is the column edge in it: nearly all of the lines around that reach that far
    /// begin a glyph at the very same x, with white space before it. The rivers of justified text
    /// wander from line to line; and the short last words of justified lines, which do start at one x
    /// now and then, do so in some lines, not in nearly all. The edge is looked for anywhere in the gap,
    /// so an indented first line still splits at the edge of its column. Lines of another size - a
    /// headline running across the columns - have no say.
    /// </summary>
    private List<OpenLine> SplitAtGutters(List<OpenLine> lines)
    {
        List<OpenLine> result = [];

        foreach (var line in lines)
        {
            var neighbours = lines
                .Where(other => other != line
                    && Math.Abs(other.CenterY - line.CenterY) <= line.Size * options.GutterReach
                    && other.Size <= line.Size * 1.3
                    && other.Size >= line.Size / 1.3)
                .ToList();

            var piece = new OpenLine();
            var reach = double.MinValue;

            foreach (var glyph in line.Glyphs.OrderBy(g => g.Bounds.Left))
            {
                if (piece.Glyphs.Count > 0
                    && glyph.Bounds.Left - reach > line.Size * options.MaxLineGap
                    && HasColumnEdge(reach, glyph.Bounds.Left, line.Size, neighbours))
                {
                    result.Add(piece);
                    piece = new OpenLine();
                }

                piece.Add(glyph);
                reach = Math.Max(reach, glyph.Bounds.Right);
            }

            result.Add(piece);
        }

        return result;
    }

    private bool HasColumnEdge(double from, double to, double size, List<OpenLine> neighbours)
    {
        // Side bearings differ from letter to letter, so an edge is a narrow band, not a line.
        var tolerance = size * 0.25;

        var candidates = neighbours
            .SelectMany(other => other.Glyphs)
            .Select(g => g.Bounds.Left)
            .Where(x => x > from + tolerance && x <= to + tolerance)
            .Order()
            .ToList();

        var tried = double.MinValue;

        foreach (var edge in candidates)
        {
            if (edge - tried <= tolerance)
            {
                continue;
            }

            tried = edge;
            var clearance = Math.Min(edge - from, size) * 0.8;
            var aligned = 0;
            var reaching = 0;
            var firstEnd = double.NaN;
            var endsDiffer = false;
            var allLast = true;

            foreach (var other in neighbours)
            {
                if (other.Left > edge + tolerance || other.Right < edge)
                {
                    continue;
                }

                reaching++;

                var starts = other.Glyphs.Where(g => Math.Abs(g.Bounds.Left - edge) <= tolerance).Take(1).ToList();

                if (starts.Count == 1 && !other.Covers(edge - clearance, edge - tolerance))
                {
                    aligned++;

                    var (end, last) = other.WordEnd(starts[0], size * options.WordGap, size * options.MaxLineGap);
                    allLast &= last;

                    if (double.IsNaN(firstEnd))
                    {
                        firstEnd = end;
                    }
                    else if (Math.Abs(end - firstEnd) > tolerance)
                    {
                        endsDiffer = true;
                    }
                }
            }

            // Words that begin and end together, each the last before a wide gap, are short last words
            // pushed to the right edge of justified lines - not the first words of a column.
            var rightAligned = !endsDiffer && allLast;

            if (aligned >= 2 && !rightAligned && aligned >= reaching * options.MinEdgeAlignment)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Stacks lines into blocks: a line joins the block above it when it lies close below its last line,
    /// overlaps it horizontally and is set at a similar size.
    /// </summary>
    internal List<LayoutBlock> BuildBlocks(IReadOnlyList<LayoutLine> lines)
    {
        List<List<LayoutLine>> blocks = [];

        foreach (var line in lines.OrderBy(l => l.Bounds.Top).ThenBy(l => l.Bounds.Left))
        {
            List<LayoutLine>? target = null;
            var bestGap = double.MaxValue;

            foreach (var block in blocks)
            {
                var last = block[^1];
                var size = Math.Max(last.Size, line.Size);
                var gap = line.Bounds.Top - last.Bounds.Bottom;

                if (gap < -size * 0.5 || gap > size * options.MaxBlockLineGap)
                {
                    continue;
                }

                if (last.Bounds.HorizontalOverlapRatio(line.Bounds) < options.MinBlockOverlap)
                {
                    continue;
                }

                var ratio = Math.Max(last.Size, line.Size) / Math.Max(Math.Min(last.Size, line.Size), 1e-9);

                if (ratio > 1.35)
                {
                    continue;
                }

                if (gap < bestGap)
                {
                    target = block;
                    bestGap = gap;
                }
            }

            if (target is null)
            {
                blocks.Add([line]);
            }
            else
            {
                target.Add(line);
            }
        }

        return [.. blocks.Select(b => new LayoutBlock(b, b.Select(l => l.Bounds).Aggregate((a, c) => a.Union(c))))];
    }

    /// <summary>
    /// Reading order by recursive XY cuts. Columns come first: where an empty vertical band runs through
    /// the whole group, everything left of it is read before everything right of it. Where none does -
    /// because a headline spans the columns - the group is cut once, horizontally, at its widest empty
    /// band, and both halves are ordered the same way. Cutting at every horizontal band instead would
    /// read across columns whenever their paragraphs happen to end at the same height.
    /// </summary>
    internal static List<LayoutBlock> OrderForReading(IReadOnlyList<LayoutBlock> blocks)
    {
        List<LayoutBlock> ordered = [];
        Cut([.. blocks], ordered);
        return ordered;
    }

    private static void Cut(List<LayoutBlock> blocks, List<LayoutBlock> output)
    {
        if (blocks.Count <= 1)
        {
            output.AddRange(blocks);
            return;
        }

        if (SplitColumns(blocks) is { } columns)
        {
            foreach (var column in columns)
            {
                Cut(column, output);
            }

            return;
        }

        if (SplitAtWidestBand(blocks) is { } halves)
        {
            Cut(halves.Above, output);
            Cut(halves.Below, output);
            return;
        }

        // Nothing separates them cleanly: top to bottom, then left to right.
        output.AddRange(blocks.OrderBy(b => b.Bounds.Top).ThenBy(b => b.Bounds.Left));
    }

    /// <summary>Groups blocks between empty vertical bands; null when there is no such band.</summary>
    private static List<List<LayoutBlock>>? SplitColumns(List<LayoutBlock> blocks)
    {
        var sorted = blocks.OrderBy(b => b.Bounds.Left).ToList();

        List<List<LayoutBlock>> groups = [[sorted[0]]];
        var reach = sorted[0].Bounds.Right;

        foreach (var block in sorted.Skip(1))
        {
            if (block.Bounds.Left >= reach)
            {
                groups.Add([block]);
            }
            else
            {
                groups[^1].Add(block);
            }

            reach = Math.Max(reach, block.Bounds.Right);
        }

        return groups.Count > 1 ? groups : null;
    }

    /// <summary>Cuts at the widest empty horizontal band; null when there is none.</summary>
    private static (List<LayoutBlock> Above, List<LayoutBlock> Below)? SplitAtWidestBand(List<LayoutBlock> blocks)
    {
        var sorted = blocks.OrderBy(b => b.Bounds.Top).ToList();

        var reach = sorted[0].Bounds.Bottom;
        var bestGap = 0.0;
        var bestIndex = -1;

        for (var i = 1; i < sorted.Count; i++)
        {
            var gap = sorted[i].Bounds.Top - reach;

            if (gap > bestGap)
            {
                bestGap = gap;
                bestIndex = i;
            }

            reach = Math.Max(reach, sorted[i].Bounds.Bottom);
        }

        return bestIndex < 0 ? null : (sorted[..bestIndex], sorted[bestIndex..]);
    }

    /// <summary>A line while it is being built.</summary>
    private sealed class OpenLine
    {
        private readonly List<GlyphBox> glyphs = [];
        private readonly List<double> heights = [];

        public double Left { get; private set; } = double.MaxValue;

        public double Right { get; private set; } = double.MinValue;

        public IReadOnlyList<GlyphBox> Glyphs => glyphs;

        /// <summary>
        /// Where the word that begins with the given glyph ends, and whether it is the last word before
        /// the end of the line or a gap wider than <paramref name="lineGap"/>.
        /// </summary>
        public (double End, bool Last) WordEnd(GlyphBox start, double wordGap, double lineGap)
        {
            var reach = start.Bounds.Right;

            foreach (var glyph in glyphs.Where(g => g.Bounds.Left > start.Bounds.Left).OrderBy(g => g.Bounds.Left))
            {
                var gap = glyph.Bounds.Left - reach;

                if (gap > wordGap)
                {
                    return (reach, gap > lineGap);
                }

                reach = Math.Max(reach, glyph.Bounds.Right);
            }

            return (reach, true);
        }

        /// <summary>Whether a glyph of the line reaches into the stripe between two x positions.</summary>
        public bool Covers(double from, double to) =>
            glyphs.Any(g => g.Bounds.Left < to && g.Bounds.Right > from);

        /// <summary>The typical glyph height of the line: the median, so punctuation does not drag it down.</summary>
        public double Size { get; private set; }

        /// <summary>Vertical band of the line's regular glyphs.</summary>
        private double top = double.MaxValue;
        private double bottom = double.MinValue;

        public double CenterY => (top + bottom) / 2;

        public bool Fits(Rect glyph, double minOverlap)
        {
            // Small glyphs - points, commas, hyphens, accents - only need to lie within the line's band.
            if (glyph.Height < Size * 0.6)
            {
                return glyph.Top >= top - Size * 0.6 && glyph.Bottom <= bottom + Size * 0.6;
            }

            // Regular glyphs must share the band and be of a size the line has seen. A line that so far
            // holds a single glyph - often an opening quote or a dash - takes its size from what follows.
            if (glyph.Height > Size * 1.8)
            {
                return glyphs.Count == 1 && glyph.Top <= bottom + Size && glyph.Bottom >= top - Size;
            }

            var overlap = Math.Min(glyph.Bottom, bottom) - Math.Max(glyph.Top, top);
            return overlap >= Math.Min(glyph.Height, bottom - top) * minOverlap;
        }

        public void Add(GlyphBox glyph)
        {
            glyphs.Add(glyph);
            Left = Math.Min(Left, glyph.Bounds.Left);
            Right = Math.Max(Right, glyph.Bounds.Right);

            if (heights.Count == 0 || glyph.Bounds.Height >= Size * 0.6)
            {
                heights.Add(glyph.Bounds.Height);
                heights.Sort();
                Size = heights[heights.Count / 2];
                top = Math.Min(top, glyph.Bounds.Top);
                bottom = Math.Max(bottom, glyph.Bounds.Bottom);
            }
        }

        public LayoutLine ToLine(double wordGap)
        {
            var ordered = glyphs.OrderBy(g => g.Bounds.Left).ToList();
            List<LayoutWord> words = [];
            List<GlyphBox> current = [ordered[0]];
            var reach = ordered[0].Bounds.Right;

            foreach (var glyph in ordered.Skip(1))
            {
                if (glyph.Bounds.Left - reach > Size * wordGap)
                {
                    words.Add(Word(current));
                    current = [];
                }

                current.Add(glyph);
                reach = Math.Max(reach, glyph.Bounds.Right);
            }

            words.Add(Word(current));

            return new LayoutLine(words, words.Select(w => w.Bounds).Aggregate((a, b) => a.Union(b)), Size);
        }

        private static LayoutWord Word(List<GlyphBox> glyphs) =>
            new(glyphs, glyphs.Select(g => g.Bounds).Aggregate((a, b) => a.Union(b)));
    }
}
