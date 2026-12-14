using System.Globalization;
using System.Text;
using OutlineText.Geometry;
using OutlineText.Layout;

namespace OutlineText.Recognition;

/// <summary>
/// Turns what a recogniser read into the text of every word, by letting all occurrences of a glyph
/// vote. A page has thousands of glyphs but only a few hundred distinct shapes; every word the
/// recogniser read with one character per glyph casts a vote per glyph. Each shape then gets the
/// character most of its occurrences were read as - one misread "rn" for "m" is outvoted by the
/// hundred places the same shape was read right.
/// </summary>
internal sealed class ConsensusReader
{
    private readonly Dictionary<ulong, Dictionary<string, int>> votes = [];
    private readonly Dictionary<LayoutWord, string> fallback = new(ReferenceEqualityComparer.Instance);
    private readonly Func<GlyphBox, ulong> signatureOf;

    public ConsensusReader(Func<GlyphBox, ulong> signatureOf) => this.signatureOf = signatureOf;

    /// <summary>Words that were read with one character per glyph and so could vote.</summary>
    public int VotingWords { get; private set; }

    /// <summary>Distinct glyph shapes that received at least one vote.</summary>
    public int LabelledShapes => votes.Count;

    /// <summary>Words the recogniser read in a slot that matched no word of the line.</summary>
    public int UnmatchedWords { get; private set; }

    /// <summary>
    /// Takes the words read on one sheet: each is matched to the words of its line by position, and a
    /// group of matched words whose characters line up with its glyphs votes.
    /// </summary>
    public void Collect(LineSheet sheet, IReadOnlyList<RecognizedWord> read)
    {
        foreach (var slotGroup in read
                     .Where(w => !string.IsNullOrWhiteSpace(w.Text))
                     .GroupBy(w => FindSlot(sheet, w.Box)))
        {
            if (slotGroup.Key is not { } slot)
            {
                UnmatchedWords += slotGroup.Count();
                continue;
            }

            CollectLine(slot, [.. slotGroup.OrderBy(w => w.Box.Left)]);
        }
    }

    private void CollectLine(LineSheet.Slot slot, List<RecognizedWord> read)
    {
        var words = slot.Line.Words;

        // Each read word goes to the layout words it covers; connected ones form a group, so a missed
        // or an extra space on either side does not break the match.
        var groupOfWord = new int[words.Count];
        Array.Fill(groupOfWord, -1);
        List<(List<int> Words, List<RecognizedWord> Read)> groups = [];

        foreach (var word in read)
        {
            List<int> covered = [];

            for (var i = 0; i < words.Count; i++)
            {
                var box = slot.WordBoxes[i];
                var overlap = Math.Min(box.Right, word.Box.Right) - Math.Max(box.Left, word.Box.Left);

                if (overlap > Math.Min(box.Width, word.Box.Width) * 0.4)
                {
                    covered.Add(i);
                }
            }

            if (covered.Count == 0)
            {
                UnmatchedWords++;
                continue;
            }

            var existing = covered.Select(i => groupOfWord[i]).Where(g => g >= 0).Distinct().ToList();
            int target;

            if (existing.Count == 0)
            {
                groups.Add(([], []));
                target = groups.Count - 1;
            }
            else
            {
                target = existing[0];

                foreach (var other in existing.Skip(1))
                {
                    groups[target].Words.AddRange(groups[other].Words);
                    groups[target].Read.AddRange(groups[other].Read);
                    groups[other].Words.Clear();
                    groups[other].Read.Clear();

                    for (var i = 0; i < groupOfWord.Length; i++)
                    {
                        if (groupOfWord[i] == other)
                        {
                            groupOfWord[i] = target;
                        }
                    }
                }
            }

            groups[target].Read.Add(word);

            foreach (var i in covered)
            {
                if (groupOfWord[i] != target)
                {
                    groupOfWord[i] = target;
                    groups[target].Words.Add(i);
                }
            }
        }

        foreach (var (wordIndices, readWords) in groups)
        {
            if (wordIndices.Count == 0)
            {
                continue;
            }

            wordIndices.Sort();

            var text = string.Concat(readWords.OrderBy(w => w.Box.Left).Select(w => w.Text.Replace(" ", string.Empty, StringComparison.Ordinal)));
            var characters = Characters(text);
            var glyphs = wordIndices.SelectMany(i => words[i].Glyphs).ToList();

            if (wordIndices.Count == 1)
            {
                fallback[words[wordIndices[0]]] = text;
            }

            if (characters.Count != glyphs.Count)
            {
                continue;
            }

            VotingWords++;

            for (var i = 0; i < glyphs.Count; i++)
            {
                var signature = signatureOf(glyphs[i]);

                if (!votes.TryGetValue(signature, out var ballot))
                {
                    votes[signature] = ballot = [];
                }

                ballot[characters[i]] = ballot.GetValueOrDefault(characters[i]) + 1;
            }
        }
    }

    /// <summary>
    /// The text of a word: its glyphs' winning characters when every glyph has one, otherwise what the
    /// recogniser read for it, otherwise nothing. The confidence is the weakest glyph's majority.
    /// </summary>
    public (string Text, double Confidence) Read(LayoutWord word, double lineSize)
    {
        var text = new StringBuilder();
        var confidence = 1.0;

        foreach (var glyph in word.Glyphs)
        {
            if (!votes.TryGetValue(signatureOf(glyph), out var ballot))
            {
                return fallback.TryGetValue(word, out var read) ? (read, 0.5) : (string.Empty, 0);
            }

            var (character, count) = ballot.MaxBy(b => b.Value);
            text.Append(Dashes.Correct(character, glyph.Bounds.Width, lineSize));
            confidence = Math.Min(confidence, (double)count / ballot.Values.Sum());
        }

        return (text.ToString(), confidence);
    }

    private static LineSheet.Slot? FindSlot(LineSheet sheet, Rect box)
    {
        var center = box.CenterY;
        return sheet.Slots.FirstOrDefault(s => center >= s.Top - 4 && center <= s.Bottom + 4);
    }

    /// <summary>The user perceived characters of a text, so "ä" written as a + combining mark counts once.</summary>
    private static List<string> Characters(string text)
    {
        List<string> characters = [];
        var enumerator = StringInfo.GetTextElementEnumerator(text.Normalize(NormalizationForm.FormC));

        while (enumerator.MoveNext())
        {
            characters.Add((string)enumerator.Current);
        }

        return characters;
    }
}

/// <summary>
/// Recognisers tell hyphen, en dash and em dash apart poorly - they look alike, a bar at mid height -
/// while the outline knows exactly how long the bar is. A dash is therefore named by its length
/// relative to the line: about a third of an em for a hyphen, half an em for an en dash, a full em for
/// an em dash.
/// </summary>
internal static class Dashes
{
    private const string Family = "-‐‑‒–—―−";

    public static string Correct(string character, double width, double lineSize)
    {
        if (character.Length != 1 || !Family.Contains(character[0]) || lineSize <= 0)
        {
            return character;
        }

        // The line size is the median glyph height, a bit over half an em in most text faces.
        var ratio = width / lineSize;

        return ratio switch
        {
            < 0.65 => "-",
            < 1.3 => "–",
            _ => "—",
        };
    }
}
