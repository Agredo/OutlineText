namespace OutlineText.Layout;

/// <summary>
/// The thresholds of the layout analysis, all relative to the size of the glyphs involved so they
/// work for 7 pt body text and 60 pt headlines alike.
/// </summary>
public sealed record LayoutOptions
{
    /// <summary>A shape taller than this many typical glyph heights is a picture or a frame, not a glyph.</summary>
    public double MaxGlyphHeight { get; init; } = 12;

    /// <summary>A shape wider than this many of its own heights is a rule or a bar, not a glyph.</summary>
    public double MaxGlyphAspect { get; init; } = 8;

    /// <summary>
    /// The widest horizontal gap, in line sizes, that always joins two glyphs into one line. A wider gap
    /// up to <see cref="MaxSpreadGap"/> is a stretched word space in justified text or a column gutter;
    /// which of the two it is, the neighbouring lines decide.
    /// </summary>
    public double MaxLineGap { get; init; } = 1.3;

    /// <summary>The widest word space, in line sizes, justified text is assumed to stretch to.</summary>
    public double MaxSpreadGap { get; init; } = 8;

    /// <summary>
    /// How far up and down, in line sizes, to look for the lines whose common left edge tells a column
    /// gutter from a stretched word space.
    /// </summary>
    public double GutterReach { get; init; } = 8;

    /// <summary>
    /// The share of the neighbouring lines reaching a gap that must begin at one x for it to be a column
    /// edge. Indented first lines are why it is not all of them.
    /// </summary>
    public double MinEdgeAlignment { get; init; } = 0.75;

    /// <summary>How much of the smaller vertical extent two glyphs must share to sit on one line.</summary>
    public double MinLineOverlap { get; init; } = 0.45;

    /// <summary>A gap wider than this many line sizes separates two words.</summary>
    public double WordGap { get; init; } = 0.3;

    /// <summary>The widest vertical gap, in line sizes, between two lines of one block.</summary>
    public double MaxBlockLineGap { get; init; } = 1.1;

    /// <summary>How much two lines must overlap horizontally to belong to one block.</summary>
    public double MinBlockOverlap { get; init; } = 0.5;
}
