using System.Globalization;

namespace OutlineText.Geometry;

/// <summary>
/// Reads SVG path data into an <see cref="Outline"/>: M, L, H, V, C, S, Q, T and Z, absolute and
/// relative. Arcs (A) do not occur in glyph outlines and are rejected.
/// </summary>
internal static class SvgPathParser
{
    public static Outline Parse(string data, FillRule fillRule)
    {
        var builder = Outline.Build(fillRule);
        var reader = new Reader(data);

        double x = 0, y = 0, startX = 0, startY = 0;
        double lastControlX = 0, lastControlY = 0;
        var lastWasCubic = false;
        var lastWasQuad = false;
        char command = '\0';

        while (reader.SkipSeparators())
        {
            if (reader.PeekCommand() is { } next)
            {
                command = next;
                reader.Advance();
            }
            else if (command is '\0')
            {
                throw new FormatException($"SVG path data must start with a command: '{data}'.");
            }
            else if (command is 'M' or 'm')
            {
                // Coordinates after a move are implicit line tos.
                command = command == 'M' ? 'L' : 'l';
            }

            var relative = char.IsLower(command);
            var ox = relative ? x : 0;
            var oy = relative ? y : 0;

            switch (char.ToUpperInvariant(command))
            {
                case 'M':
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    startX = x;
                    startY = y;
                    builder.MoveTo(x, y);
                    lastWasCubic = lastWasQuad = false;
                    break;

                case 'L':
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.LineTo(x, y);
                    lastWasCubic = lastWasQuad = false;
                    break;

                case 'H':
                    x = ox + reader.Number();
                    builder.LineTo(x, y);
                    lastWasCubic = lastWasQuad = false;
                    break;

                case 'V':
                    y = oy + reader.Number();
                    builder.LineTo(x, y);
                    lastWasCubic = lastWasQuad = false;
                    break;

                case 'C':
                {
                    var c1x = ox + reader.Number();
                    var c1y = oy + reader.Number();
                    var c2x = ox + reader.Number();
                    var c2y = oy + reader.Number();
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.CubicTo(c1x, c1y, c2x, c2y, x, y);
                    (lastControlX, lastControlY, lastWasCubic, lastWasQuad) = (c2x, c2y, true, false);
                    break;
                }

                case 'S':
                {
                    var c1x = lastWasCubic ? 2 * x - lastControlX : x;
                    var c1y = lastWasCubic ? 2 * y - lastControlY : y;
                    var c2x = ox + reader.Number();
                    var c2y = oy + reader.Number();
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.CubicTo(c1x, c1y, c2x, c2y, x, y);
                    (lastControlX, lastControlY, lastWasCubic, lastWasQuad) = (c2x, c2y, true, false);
                    break;
                }

                case 'Q':
                {
                    var cx = ox + reader.Number();
                    var cy = oy + reader.Number();
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.QuadTo(cx, cy, x, y);
                    (lastControlX, lastControlY, lastWasCubic, lastWasQuad) = (cx, cy, false, true);
                    break;
                }

                case 'T':
                {
                    var cx = lastWasQuad ? 2 * x - lastControlX : x;
                    var cy = lastWasQuad ? 2 * y - lastControlY : y;
                    x = ox + reader.Number();
                    y = oy + reader.Number();
                    builder.QuadTo(cx, cy, x, y);
                    (lastControlX, lastControlY, lastWasCubic, lastWasQuad) = (cx, cy, false, true);
                    break;
                }

                case 'Z':
                    builder.Close();
                    x = startX;
                    y = startY;
                    lastWasCubic = lastWasQuad = false;
                    break;

                case 'A':
                    throw new NotSupportedException("Arcs (A) are not supported in glyph outlines.");

                default:
                    throw new FormatException($"Unknown SVG path command '{command}'.");
            }
        }

        return builder.ToOutline();
    }

    private ref struct Reader(string text)
    {
        private int position;

        /// <summary>Skips whitespace and commas; false at the end.</summary>
        public bool SkipSeparators()
        {
            while (position < text.Length && (char.IsWhiteSpace(text[position]) || text[position] == ','))
            {
                position++;
            }

            return position < text.Length;
        }

        public readonly char? PeekCommand() =>
            position < text.Length && "MmLlHhVvCcSsQqTtZzAa".Contains(text[position]) ? text[position] : null;

        public void Advance() => position++;

        public double Number()
        {
            SkipSeparators();

            var start = position;

            if (position < text.Length && text[position] is '+' or '-')
            {
                position++;
            }

            var seenDot = false;
            var seenExponent = false;

            while (position < text.Length)
            {
                var c = text[position];

                if (char.IsAsciiDigit(c))
                {
                    position++;
                }
                else if (c == '.' && !seenDot && !seenExponent)
                {
                    seenDot = true;
                    position++;
                }
                else if (c is 'e' or 'E' && !seenExponent)
                {
                    seenExponent = true;
                    position++;

                    if (position < text.Length && text[position] is '+' or '-')
                    {
                        position++;
                    }
                }
                else
                {
                    break;
                }
            }

            if (start == position)
            {
                throw new FormatException($"Expected a number at position {start} of '{text}'.");
            }

            return double.Parse(text.AsSpan(start, position - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }
}
