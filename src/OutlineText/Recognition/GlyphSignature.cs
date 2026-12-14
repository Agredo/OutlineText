using OutlineText.Geometry;
using OutlineText.Model;

namespace OutlineText.Recognition;

/// <summary>
/// A fingerprint of a glyph's shape at the size it is drawn: the same letter of the same font at the
/// same size gets the same fingerprint, wherever it stands and whether or not the outline instance is
/// shared. Different sizes stay apart on purpose - "o" and "O" differ mainly in size.
/// </summary>
internal static class GlyphSignature
{
    /// <summary>Resolution of the fingerprint: one two-hundredth of the glyph's height.</summary>
    private const double Steps = 200;

    public static ulong Of(PlacedOutline shape)
    {
        var outline = shape.Outline;
        var bounds = outline.Bounds;
        var grid = Math.Max(bounds.Height, bounds.Width) / Steps;

        if (grid <= 0)
        {
            return 0;
        }

        var hash = Fnv.Offset;

        // The drawn size, rounded to half a percent, keeps sizes apart without splitting on noise.
        hash = Fnv.Mix(hash, (long)Math.Round(Math.Log(Math.Max(bounds.Height * shape.Scale, 1e-9)) * 200));

        foreach (var kind in outline.Kinds)
        {
            hash = Fnv.Mix(hash, (long)kind);
        }

        var points = outline.Points;

        for (var i = 0; i < points.Length; i += 2)
        {
            hash = Fnv.Mix(hash, (long)Math.Round((points[i] - bounds.X) / grid));
            hash = Fnv.Mix(hash, (long)Math.Round((points[i + 1] - bounds.Y) / grid));
        }

        return hash;
    }

    /// <summary>64 bit FNV-1a: deterministic across runs and processes, and no dependency.</summary>
    private static class Fnv
    {
        public const ulong Offset = 14695981039346656037;
        private const ulong Prime = 1099511628211;

        public static ulong Mix(ulong hash, long value)
        {
            for (var i = 0; i < 8; i++)
            {
                hash ^= (byte)(value >> (i * 8));
                hash *= Prime;
            }

            return hash;
        }
    }
}
