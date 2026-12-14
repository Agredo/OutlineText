namespace OutlineText.Geometry;

/// <summary>The kinds of segments an <see cref="Outline"/> is made of.</summary>
public enum SegmentKind : byte
{
    MoveTo,
    LineTo,
    QuadTo,
    CubicTo,
    Close,
}

/// <summary>
/// The outline of one glyph - or of any other filled shape - as straight and curved segments, in its
/// own coordinates. Immutable: a page usually places the same outline many times, and every place
/// shares the instance.
/// </summary>
/// <remarks>Points live in one flat array to keep a page with tens of thousands of glyphs cheap.</remarks>
public sealed class Outline
{
    private readonly SegmentKind[] kinds;
    private readonly double[] points;

    internal Outline(SegmentKind[] kinds, double[] points, FillRule fillRule)
    {
        this.kinds = kinds;
        this.points = points;
        FillRule = fillRule;
        Bounds = ComputeBounds(points);
    }

    /// <summary>How overlapping sub paths are filled. Fonts use non-zero winding.</summary>
    public FillRule FillRule { get; }

    /// <summary>Bounding box of all points, control points included.</summary>
    public Rect Bounds { get; }

    public int SegmentCount => kinds.Length;

    public bool IsEmpty => kinds.Length == 0;

    /// <summary>Starts an outline.</summary>
    public static OutlineBuilder Build(FillRule fillRule = FillRule.NonZero) => new(fillRule);

    /// <summary>Reads SVG path data (<c>M 0 0 L 10 0 Z</c>), the format most tools can export outlines in.</summary>
    public static Outline FromSvgPath(string data, FillRule fillRule = FillRule.NonZero) =>
        SvgPathParser.Parse(data, fillRule);

    /// <summary>Visits the segments in order.</summary>
    public void Replay(IOutlineSink sink)
    {
        var p = 0;

        foreach (var kind in kinds)
        {
            switch (kind)
            {
                case SegmentKind.MoveTo:
                    sink.MoveTo(points[p], points[p + 1]);
                    p += 2;
                    break;

                case SegmentKind.LineTo:
                    sink.LineTo(points[p], points[p + 1]);
                    p += 2;
                    break;

                case SegmentKind.QuadTo:
                    sink.QuadTo(points[p], points[p + 1], points[p + 2], points[p + 3]);
                    p += 4;
                    break;

                case SegmentKind.CubicTo:
                    sink.CubicTo(points[p], points[p + 1], points[p + 2], points[p + 3], points[p + 4], points[p + 5]);
                    p += 6;
                    break;

                case SegmentKind.Close:
                    sink.Close();
                    break;
            }
        }
    }

    /// <summary>
    /// The outline as closed polygons, curves replaced by straight pieces no further than
    /// <paramref name="tolerance"/> from the curve, moved by an offset and scaled.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<(double X, double Y)>> Flatten(double tolerance, double offsetX = 0, double offsetY = 0, double scale = 1)
    {
        var flattener = new Flattener(tolerance / Math.Max(scale, 1e-9), offsetX, offsetY, scale);
        Replay(flattener);
        return flattener.Finish();
    }

    /// <summary>The raw points, in the order the segments use them. For signatures and tests.</summary>
    internal ReadOnlySpan<double> Points => points;

    internal ReadOnlySpan<SegmentKind> Kinds => kinds;

    private static Rect ComputeBounds(double[] points)
    {
        if (points.Length < 2)
        {
            return Rect.Empty;
        }

        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;

        for (var i = 0; i < points.Length; i += 2)
        {
            minX = Math.Min(minX, points[i]);
            maxX = Math.Max(maxX, points[i]);
            minY = Math.Min(minY, points[i + 1]);
            maxY = Math.Max(maxY, points[i + 1]);
        }

        return Rect.FromEdges(minX, minY, maxX, maxY);
    }

    /// <summary>Turns segments into polygons.</summary>
    private sealed class Flattener(double tolerance, double offsetX, double offsetY, double scale) : IOutlineSink
    {
        private readonly List<IReadOnlyList<(double, double)>> polygons = [];
        private List<(double X, double Y)>? current;
        private double x, y, startX, startY;

        public void MoveTo(double px, double py)
        {
            Commit();
            current = [];
            x = startX = px;
            y = startY = py;
            Add(px, py);
        }

        public void LineTo(double px, double py)
        {
            EnsureStarted();
            x = px;
            y = py;
            Add(px, py);
        }

        public void QuadTo(double cx, double cy, double px, double py)
        {
            // A quadratic is a cubic with both control points two thirds of the way to its control point.
            CubicTo(
                x + 2.0 / 3.0 * (cx - x), y + 2.0 / 3.0 * (cy - y),
                px + 2.0 / 3.0 * (cx - px), py + 2.0 / 3.0 * (cy - py),
                px, py);
        }

        public void CubicTo(double c1x, double c1y, double c2x, double c2y, double px, double py)
        {
            EnsureStarted();

            // Enough steps that no piece strays further than the tolerance from the curve.
            var length = Distance(x, y, c1x, c1y) + Distance(c1x, c1y, c2x, c2y) + Distance(c2x, c2y, px, py);
            var steps = Math.Clamp((int)Math.Ceiling(Math.Sqrt(length / Math.Max(tolerance, 1e-9))), 1, 64);

            var x0 = x;
            var y0 = y;

            for (var i = 1; i <= steps; i++)
            {
                var t = (double)i / steps;
                var u = 1 - t;
                var a = u * u * u;
                var b = 3 * u * u * t;
                var c = 3 * u * t * t;
                var d = t * t * t;

                Add(a * x0 + b * c1x + c * c2x + d * px, a * y0 + b * c1y + c * c2y + d * py);
            }

            x = px;
            y = py;
        }

        public void Close()
        {
            Commit();
            x = startX;
            y = startY;
        }

        public IReadOnlyList<IReadOnlyList<(double X, double Y)>> Finish()
        {
            Commit();
            return polygons;
        }

        private void EnsureStarted()
        {
            if (current is null)
            {
                current = [];
                startX = x;
                startY = y;
                Add(x, y);
            }
        }

        private void Add(double px, double py) =>
            current!.Add((px * scale + offsetX, py * scale + offsetY));

        private void Commit()
        {
            if (current is { Count: >= 3 })
            {
                polygons.Add(current);
            }

            current = null;
        }

        private static double Distance(double ax, double ay, double bx, double by) =>
            Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
    }
}

/// <summary>How a shape whose sub paths overlap is filled.</summary>
public enum FillRule
{
    /// <summary>Inside where the outline winds around the point at least once in total. Used by fonts.</summary>
    NonZero,

    /// <summary>Inside where an odd number of sub paths surround the point.</summary>
    EvenOdd,
}

/// <summary>Receives the segments of an outline.</summary>
public interface IOutlineSink
{
    void MoveTo(double x, double y);

    void LineTo(double x, double y);

    void QuadTo(double cx, double cy, double x, double y);

    void CubicTo(double c1x, double c1y, double c2x, double c2y, double x, double y);

    void Close();
}

/// <summary>Collects segments into an <see cref="Outline"/>.</summary>
public sealed class OutlineBuilder : IOutlineSink
{
    private readonly List<SegmentKind> kinds = [];
    private readonly List<double> points = [];
    private readonly FillRule fillRule;

    internal OutlineBuilder(FillRule fillRule) => this.fillRule = fillRule;

    public void MoveTo(double x, double y)
    {
        kinds.Add(SegmentKind.MoveTo);
        points.Add(x);
        points.Add(y);
    }

    public void LineTo(double x, double y)
    {
        kinds.Add(SegmentKind.LineTo);
        points.Add(x);
        points.Add(y);
    }

    public void QuadTo(double cx, double cy, double x, double y)
    {
        kinds.Add(SegmentKind.QuadTo);
        points.AddRange([cx, cy, x, y]);
    }

    public void CubicTo(double c1x, double c1y, double c2x, double c2y, double x, double y)
    {
        kinds.Add(SegmentKind.CubicTo);
        points.AddRange([c1x, c1y, c2x, c2y, x, y]);
    }

    public void Close() => kinds.Add(SegmentKind.Close);

    public Outline ToOutline() => new([.. kinds], [.. points], fillRule);
}
