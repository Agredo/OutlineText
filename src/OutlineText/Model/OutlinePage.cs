using OutlineText.Geometry;

namespace OutlineText.Model;

/// <summary>One filled shape on a page: an outline placed at an offset, optionally scaled.</summary>
/// <param name="Outline">The shape. The same instance may be placed many times.</param>
/// <param name="X">Horizontal offset of the outline's origin on the page.</param>
/// <param name="Y">Vertical offset of the outline's origin on the page (y down).</param>
/// <param name="Scale">Uniform scale applied to the outline before it is moved.</param>
public sealed record PlacedOutline(Outline Outline, double X, double Y, double Scale = 1)
{
    /// <summary>Where the shape ends up on the page.</summary>
    public Rect Bounds { get; } = new(
        Outline.Bounds.X * Scale + X,
        Outline.Bounds.Y * Scale + Y,
        Outline.Bounds.Width * Scale,
        Outline.Bounds.Height * Scale);
}

/// <summary>
/// A page of shapes, the input of OutlineText. Text and graphics are not told apart up front: the
/// engine decides which shapes look like glyphs.
/// </summary>
public sealed class OutlinePage
{
    private readonly List<PlacedOutline> shapes = [];

    public OutlinePage(double width, double height)
    {
        Width = width;
        Height = height;
    }

    public double Width { get; }

    public double Height { get; }

    public IReadOnlyList<PlacedOutline> Shapes => shapes;

    public OutlinePage Add(Outline outline, double x, double y, double scale = 1)
    {
        if (!outline.IsEmpty)
        {
            shapes.Add(new PlacedOutline(outline, x, y, scale));
        }

        return this;
    }
}
