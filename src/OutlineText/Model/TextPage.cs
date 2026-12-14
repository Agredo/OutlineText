using OutlineText.Geometry;

namespace OutlineText.Model;

/// <summary>A word found on the page.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Bounds">Where it is, in page units.</param>
/// <param name="Shapes">Indices into <see cref="OutlinePage.Shapes"/> of the glyphs it is made of, left to right.</param>
/// <param name="Confidence">How sure the engine is, from 0 to 1.</param>
public sealed record TextWord(string Text, Rect Bounds, IReadOnlyList<int> Shapes, double Confidence);

/// <summary>A line of text: words on one baseline, left to right.</summary>
public sealed record TextLine(IReadOnlyList<TextWord> Words, Rect Bounds)
{
    public string Text => string.Join(' ', Words.Select(w => w.Text));
}

/// <summary>A block of text: lines that belong together, top to bottom - a paragraph, a column piece, a headline.</summary>
public sealed record TextBlock(IReadOnlyList<TextLine> Lines, Rect Bounds)
{
    /// <summary>The lines joined with spaces; words hyphenated across lines are joined again.</summary>
    public string Text => TextJoiner.JoinLines(Lines.Select(l => l.Text));
}

/// <summary>The text of a page, in reading order.</summary>
public sealed record TextPage(double Width, double Height, IReadOnlyList<TextBlock> Blocks)
{
    /// <summary>Every block, separated by blank lines.</summary>
    public string Text => string.Join("\n\n", Blocks.Select(b => b.Text));

    /// <summary>Every word of the page, in reading order.</summary>
    public IEnumerable<TextWord> Words => Blocks.SelectMany(b => b.Lines).SelectMany(l => l.Words);
}

internal static class TextJoiner
{
    /// <summary>
    /// Joins the lines of a block. A line ending in a hyphen right after a lower case letter continues
    /// its word on the next line ("Bürger-" + "meister"); other hyphens stay: before a capital
    /// ("E-" + "Mail") and as the suspended hyphen before a conjunction ("Fußgänger-" + "und Radbrücke").
    /// </summary>
    public static string JoinLines(IEnumerable<string> lines)
    {
        var text = new System.Text.StringBuilder();

        foreach (var line in lines)
        {
            if (text.Length == 0)
            {
                text.Append(line);
                continue;
            }

            var length = text.Length;

            if (length >= 2
                && text[length - 1] == '-'
                && char.IsLower(text[length - 2])
                && line.Length > 0
                && char.IsLower(line[0])
                && !SuspendedHyphenFollowers.Contains(FirstWord(line)))
            {
                text.Length--;
                text.Append(line);
            }
            else
            {
                text.Append(' ').Append(line);
            }
        }

        return text.ToString();
    }

    /// <summary>Words that follow a suspended hyphen, as in "Ein- und Ausfahrt" or "Rad- oder Fußweg".</summary>
    private static readonly HashSet<string> SuspendedHyphenFollowers =
        new(["und", "oder", "bzw.", "sowie", "bis", "als", "wie", "noch", "and", "or"], StringComparer.Ordinal);

    private static string FirstWord(string line)
    {
        var end = line.IndexOf(' ');
        return end < 0 ? line : line[..end];
    }
}
