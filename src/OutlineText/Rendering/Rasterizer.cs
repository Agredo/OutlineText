using OutlineText.Geometry;

namespace OutlineText.Rendering;

/// <summary>
/// Fills outlines into a <see cref="GrayImage"/>. A small scanline rasterizer with 4 × 4 supersampling:
/// smooth enough for a text recogniser, and without any native dependency.
/// </summary>
public static class Rasterizer
{
    private const int Samples = 4;

    /// <summary>
    /// Draws an outline in black. <paramref name="scale"/> maps outline units to pixels and the offset
    /// moves the outline's origin to that pixel position.
    /// </summary>
    public static void Fill(GrayImage image, Outline outline, double offsetX, double offsetY, double scale)
    {
        var polygons = outline.Flatten(0.2, offsetX, offsetY, scale);

        if (polygons.Count == 0)
        {
            return;
        }

        // Edges in supersampled coordinates.
        List<Edge> edges = [];
        double minY = double.MaxValue, maxY = double.MinValue;

        foreach (var polygon in polygons)
        {
            for (var i = 0; i < polygon.Count; i++)
            {
                var (x0, y0) = polygon[i];
                var (x1, y1) = polygon[(i + 1) % polygon.Count];

                if (Math.Abs(y1 - y0) < 1e-12)
                {
                    continue;
                }

                edges.Add(new Edge(x0 * Samples, y0 * Samples, x1 * Samples, y1 * Samples));
                minY = Math.Min(minY, Math.Min(y0, y1));
                maxY = Math.Max(maxY, Math.Max(y0, y1));
            }
        }

        var firstRow = Math.Max(0, (int)Math.Floor(minY));
        var lastRow = Math.Min(image.Height - 1, (int)Math.Ceiling(maxY));

        if (firstRow > lastRow)
        {
            return;
        }

        var coverage = new int[image.Width];
        var crossings = new List<(double X, int Winding)>();

        for (var row = firstRow; row <= lastRow; row++)
        {
            Array.Clear(coverage);
            var touched = false;

            for (var sub = 0; sub < Samples; sub++)
            {
                var sampleY = row * Samples + sub + 0.5;

                crossings.Clear();

                foreach (var edge in edges)
                {
                    if (edge.Crosses(sampleY, out var crossX))
                    {
                        crossings.Add((crossX, edge.Winding));
                    }
                }

                if (crossings.Count < 2)
                {
                    continue;
                }

                crossings.Sort((a, b) => a.X.CompareTo(b.X));

                var winding = 0;

                for (var i = 0; i < crossings.Count - 1; i++)
                {
                    winding += crossings[i].Winding;

                    var inside = outline.FillRule == FillRule.NonZero ? winding != 0 : (i % 2) == 0;

                    if (!inside)
                    {
                        continue;
                    }

                    // Sample columns whose centres lie between the two crossings.
                    var from = (int)Math.Ceiling(crossings[i].X - 0.5);
                    var to = (int)Math.Floor(crossings[i + 1].X - 0.5);

                    from = Math.Max(from, 0);
                    to = Math.Min(to, image.Width * Samples - 1);

                    for (var sx = from; sx <= to; sx++)
                    {
                        coverage[sx / Samples]++;
                        touched = true;
                    }
                }
            }

            if (!touched)
            {
                continue;
            }

            for (var x = 0; x < image.Width; x++)
            {
                if (coverage[x] == 0)
                {
                    continue;
                }

                var ink = coverage[x] * 255 / (Samples * Samples);
                var value = image[x, row] - ink;
                image[x, row] = (byte)Math.Max(0, value);
            }
        }
    }

    private readonly struct Edge
    {
        private readonly double x0, y0, x1, y1;

        public Edge(double ax, double ay, double bx, double by)
        {
            // Stored top to bottom; the winding remembers the original direction.
            if (ay <= by)
            {
                (x0, y0, x1, y1) = (ax, ay, bx, by);
                Winding = 1;
            }
            else
            {
                (x0, y0, x1, y1) = (bx, by, ax, ay);
                Winding = -1;
            }
        }

        public int Winding { get; }

        public bool Crosses(double y, out double x)
        {
            if (y < y0 || y >= y1)
            {
                x = 0;
                return false;
            }

            x = x0 + (y - y0) * (x1 - x0) / (y1 - y0);
            return true;
        }
    }
}
