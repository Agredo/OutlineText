namespace OutlineText.Geometry;

/// <summary>An axis aligned rectangle in page units, y pointing down.</summary>
public readonly record struct Rect(double X, double Y, double Width, double Height)
{
    public static Rect Empty { get; } = new(0, 0, 0, 0);

    public double Left => X;

    public double Top => Y;

    public double Right => X + Width;

    public double Bottom => Y + Height;

    public double CenterX => X + Width / 2;

    public double CenterY => Y + Height / 2;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public static Rect FromEdges(double left, double top, double right, double bottom) =>
        new(left, top, right - left, bottom - top);

    public Rect Union(Rect other)
    {
        if (IsEmpty)
        {
            return other;
        }

        if (other.IsEmpty)
        {
            return this;
        }

        return FromEdges(
            Math.Min(Left, other.Left),
            Math.Min(Top, other.Top),
            Math.Max(Right, other.Right),
            Math.Max(Bottom, other.Bottom));
    }

    public Rect Offset(double dx, double dy) => this with { X = X + dx, Y = Y + dy };

    /// <summary>How much of the shorter of the two vertical extents the rectangles share, from 0 to 1.</summary>
    public double VerticalOverlapRatio(Rect other)
    {
        var overlap = Math.Min(Bottom, other.Bottom) - Math.Max(Top, other.Top);
        var shorter = Math.Min(Height, other.Height);

        return shorter <= 0 ? 0 : Math.Clamp(overlap / shorter, 0, 1);
    }

    /// <summary>How much of the narrower of the two horizontal extents the rectangles share, from 0 to 1.</summary>
    public double HorizontalOverlapRatio(Rect other)
    {
        var overlap = Math.Min(Right, other.Right) - Math.Max(Left, other.Left);
        var narrower = Math.Min(Width, other.Width);

        return narrower <= 0 ? 0 : Math.Clamp(overlap / narrower, 0, 1);
    }

    public override string ToString() =>
        FormattableString.Invariant($"[{X:0.##}, {Y:0.##}, {Width:0.##} × {Height:0.##}]");
}
