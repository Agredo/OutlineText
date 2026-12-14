using System.Text.Json;
using OutlineText.Geometry;

namespace OutlineText.Model;

/// <summary>
/// A plain JSON format for pages of outlines - handy for tests, fixtures and for handing pages between
/// tools:
/// <code>
/// {
///   "width": 595, "height": 842,
///   "outlines": { "a": "M 0 0 L 10 0 ... Z", "b": "..." },
///   "shapes": [ ["a", 72.0, 100.5], ["b", 80.3, 100.5, 1.25] ]
/// }
/// </code>
/// Outlines are SVG path data, y pointing down; a shape is an outline key, its offset and an optional scale.
/// </summary>
public static class OutlinePageJson
{
    public static OutlinePage Load(Stream stream)
    {
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;

        var page = new OutlinePage(root.GetProperty("width").GetDouble(), root.GetProperty("height").GetDouble());
        var outlines = new Dictionary<string, Outline>(StringComparer.Ordinal);

        foreach (var entry in root.GetProperty("outlines").EnumerateObject())
        {
            outlines[entry.Name] = Outline.FromSvgPath(entry.Value.GetString() ?? string.Empty);
        }

        foreach (var shape in root.GetProperty("shapes").EnumerateArray())
        {
            var key = shape[0].GetString() ?? throw new FormatException("A shape needs an outline key.");
            var scale = shape.GetArrayLength() > 3 ? shape[3].GetDouble() : 1;

            if (!outlines.TryGetValue(key, out var outline))
            {
                throw new FormatException($"Unknown outline '{key}'.");
            }

            page.Add(outline, shape[1].GetDouble(), shape[2].GetDouble(), scale);
        }

        return page;
    }

    public static OutlinePage Load(string path)
    {
        using var file = File.OpenRead(path);
        return Load(file);
    }
}
