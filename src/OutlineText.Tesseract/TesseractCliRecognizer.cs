using System.Diagnostics;
using System.Globalization;
using OutlineText.Geometry;
using OutlineText.Recognition;
using OutlineText.Rendering;

namespace OutlineText.Tesseract;

/// <summary>Settings of <see cref="TesseractCliRecognizer"/>.</summary>
public sealed record TesseractOptions
{
    /// <summary>The tesseract executable; found on the PATH by default.</summary>
    public string Executable { get; init; } = "tesseract";

    /// <summary>Trained data to use, for example <c>deu</c> or <c>deu+eng</c>.</summary>
    public string Language { get; init; } = "deu";

    /// <summary>
    /// Page segmentation mode. 6 - "a single uniform block of text" - fits the line sheets OutlineText
    /// draws: straight lines of one size, one under the other.
    /// </summary>
    public int PageSegmentationMode { get; init; } = 6;

    /// <summary>Extra <c>-c name=value</c> settings.</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>();
}

/// <summary>
/// Recognises text by running the <c>tesseract</c> command line tool on the image and reading its TSV
/// output. No native binding is involved, so any Tesseract 4 or 5 that is installed works - on Linux
/// from the distribution's packages, on Windows from the UB Mannheim installer.
/// </summary>
public sealed class TesseractCliRecognizer(TesseractOptions? options = null) : ITextRecognizer
{
    private readonly TesseractOptions options = options ?? new TesseractOptions();

    public async Task<IReadOnlyList<RecognizedWord>> RecognizeAsync(GrayImage image, CancellationToken cancellationToken = default)
    {
        var input = Path.Combine(Path.GetTempPath(), $"outlinetext-{Guid.NewGuid():N}.pgm");

        try
        {
            image.SavePgm(input);

            var start = new ProcessStartInfo(options.Executable)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            start.ArgumentList.Add(input);
            start.ArgumentList.Add("stdout");
            start.ArgumentList.Add("-l");
            start.ArgumentList.Add(options.Language);
            start.ArgumentList.Add("--psm");
            start.ArgumentList.Add(options.PageSegmentationMode.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add("--dpi");
            start.ArgumentList.Add("300");

            foreach (var (name, value) in options.Variables)
            {
                start.ArgumentList.Add("-c");
                start.ArgumentList.Add($"{name}={value}");
            }

            start.ArgumentList.Add("tsv");

            using var process = Process.Start(start)
                ?? throw new InvalidOperationException($"'{options.Executable}' could not be started.");

            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errors = process.StandardError.ReadToEndAsync(cancellationToken);

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Tesseract failed with exit code {process.ExitCode}: {(await errors.ConfigureAwait(false)).Trim()}");
            }

            return ParseTsv(await output.ConfigureAwait(false));
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new InvalidOperationException(
                $"Tesseract was not found ('{options.Executable}'). Install it and its '{options.Language}' language data, or set TesseractOptions.Executable.",
                ex);
        }
        finally
        {
            try
            {
                File.Delete(input);
            }
            catch (IOException)
            {
                // A temp file left behind is harmless.
            }
        }
    }

    /// <summary>Reads the word rows (level 5) of Tesseract's TSV output.</summary>
    internal static IReadOnlyList<RecognizedWord> ParseTsv(string tsv)
    {
        List<RecognizedWord> words = [];

        foreach (var line in tsv.Split('\n'))
        {
            var columns = line.TrimEnd('\r').Split('\t');

            if (columns.Length < 12 || columns[0] != "5")
            {
                continue;
            }

            var text = columns[11].Trim();

            if (text.Length == 0
                || !int.TryParse(columns[6], CultureInfo.InvariantCulture, out var left)
                || !int.TryParse(columns[7], CultureInfo.InvariantCulture, out var top)
                || !int.TryParse(columns[8], CultureInfo.InvariantCulture, out var width)
                || !int.TryParse(columns[9], CultureInfo.InvariantCulture, out var height))
            {
                continue;
            }

            var confidence = double.TryParse(columns[10], NumberStyles.Float, CultureInfo.InvariantCulture, out var c)
                ? Math.Clamp(c / 100, 0, 1)
                : 0;

            words.Add(new RecognizedWord(text, new Rect(left, top, width, height), confidence));
        }

        return words;
    }
}
