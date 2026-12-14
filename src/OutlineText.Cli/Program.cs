using System.Diagnostics;
using OutlineText;
using OutlineText.Model;
using OutlineText.Tesseract;

// OutlineText.Cli <page.json> [--lang deu] [--words]
//
// Reads a page of outlines (OutlinePageJson) and prints its text, block by block. --words prints every
// word with its position and confidence instead. Statistics go to stderr.

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("OutlineText.Cli <page.json> [--lang deu] [--words]");
    return 1;
}

var language = "deu";
var showWords = false;

for (var i = 1; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--lang" when i + 1 < args.Length:
            language = args[++i];
            break;
        case "--words":
            showWords = true;
            break;
    }
}

var page = OutlinePageJson.Load(args[0]);
var engine = new OutlineTextEngine(new TesseractCliRecognizer(new TesseractOptions { Language = language }));

var watch = Stopwatch.StartNew();
var result = await engine.ReadAsync(page);
watch.Stop();

if (showWords)
{
    foreach (var word in result.Page.Words)
    {
        Console.WriteLine($"{word.Bounds}\t{word.Confidence:0.00}\t{word.Text}");
    }
}
else
{
    Console.WriteLine(result.Page.Text);
}

var s = result.Statistics;
Console.Error.WriteLine(
    $"{s.Glyphs} Glyphen, {s.DistinctGlyphs} verschiedene Formen, {s.Lines} Zeilen, {s.Sheets} Bögen, " +
    $"{s.VotingWords} abstimmende Wörter, {s.LabelledShapes} Formen benannt · {watch.ElapsedMilliseconds} ms");

return 0;
