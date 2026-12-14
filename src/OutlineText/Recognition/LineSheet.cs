using OutlineText.Geometry;
using OutlineText.Layout;
using OutlineText.Model;
using OutlineText.Rendering;

namespace OutlineText.Recognition;

/// <summary>
/// Every text line of a page drawn straight, at one size, one under the other, so a recogniser reads
/// them in a single pass and never has to find columns itself. Each line occupies a slot; a word read
/// in a slot belongs to that line.
/// </summary>
internal sealed class LineSheet
{
    /// <summary>Height of a line's typical glyph on the sheet, in pixels. Large enough for any OCR engine.</summary>
    public const double GlyphHeight = 40;

    private const int Margin = 24;

    private readonly List<Slot> slots = [];

    private LineSheet(GrayImage image) => Image = image;

    public GrayImage Image { get; }

    public IReadOnlyList<Slot> Slots => slots;

    /// <summary>
    /// Draws lines onto sheets no taller than <paramref name="maxHeight"/> pixels; long pages give
    /// several sheets.
    /// </summary>
    public static IReadOnlyList<LineSheet> Draw(OutlinePage page, IReadOnlyList<LayoutLine> lines, int maxHeight = 16000)
    {
        List<LineSheet> sheets = [];
        List<(LayoutLine Line, double Scale, int Height, int Width)> pending = [];
        var height = Margin;

        foreach (var line in lines)
        {
            var scale = GlyphHeight / Math.Max(line.Size, 1e-9);
            var slotHeight = (int)Math.Ceiling(line.Bounds.Height * scale) + 2;
            var slotWidth = (int)Math.Ceiling(line.Bounds.Width * scale) + 2;
            var advance = slotHeight + (int)(GlyphHeight * 0.9);

            if (pending.Count > 0 && height + advance + Margin > maxHeight)
            {
                sheets.Add(Render(page, pending));
                pending.Clear();
                height = Margin;
            }

            pending.Add((line, scale, slotHeight, slotWidth));
            height += advance;
        }

        if (pending.Count > 0)
        {
            sheets.Add(Render(page, pending));
        }

        return sheets;
    }

    private static LineSheet Render(OutlinePage page, List<(LayoutLine Line, double Scale, int Height, int Width)> lines)
    {
        var width = lines.Max(l => l.Width) + 2 * Margin;
        var height = Margin + lines.Sum(l => l.Height + (int)(GlyphHeight * 0.9)) + Margin;

        var sheet = new LineSheet(new GrayImage(width, height));
        var top = Margin;

        foreach (var (line, scale, slotHeight, _) in lines)
        {
            var originX = Margin - line.Bounds.Left * scale;
            var originY = top - line.Bounds.Top * scale;

            List<Rect> words = [];

            foreach (var word in line.Words)
            {
                foreach (var glyph in word.Glyphs)
                {
                    var shape = page.Shapes[glyph.Shape];
                    Rasterizer.Fill(
                        sheet.Image,
                        shape.Outline,
                        originX + shape.X * scale,
                        originY + shape.Y * scale,
                        shape.Scale * scale);
                }

                words.Add(new Rect(
                    originX + word.Bounds.X * scale,
                    originY + word.Bounds.Y * scale,
                    word.Bounds.Width * scale,
                    word.Bounds.Height * scale));
            }

            sheet.slots.Add(new Slot(line, top, top + slotHeight, words));
            top += slotHeight + (int)(GlyphHeight * 0.9);
        }

        return sheet;
    }

    /// <summary>Where a line sits on the sheet, and where its words are.</summary>
    internal sealed record Slot(LayoutLine Line, double Top, double Bottom, IReadOnlyList<Rect> WordBoxes)
    {
        public double Center => (Top + Bottom) / 2;
    }
}
