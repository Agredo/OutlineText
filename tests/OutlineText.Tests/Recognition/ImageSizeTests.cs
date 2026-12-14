using OutlineText.Model;
using OutlineText.Recognition;
using OutlineText.Rendering;
using Xunit;

namespace OutlineText.Tests.Recognition;

public class ImageSizeTests
{
    [Fact]
    public async Task Sheets_respect_the_size_limit_of_the_recogniser()
    {
        var page = new OutlinePage(2000, 1000);

        for (var line = 0; line < 40; line++)
        {
            TestPages.Words(page, 10, 20 + line * 7, 5, "aaaa", "bbbb", "cccc");
        }

        // One line far wider than the limit allows at the usual glyph height.
        TestPages.Words(page, 10, 400, 5, [.. Enumerable.Repeat("dddddddd", 40)]);

        var recognizer = new Measuring(600);
        var result = await new OutlineTextEngine(recognizer).ReadAsync(page);

        Assert.True(recognizer.Sizes.Count > 1, "A page this long needs more than one sheet.");
        Assert.Equal(recognizer.Sizes.Count, result.Statistics.Sheets);
        Assert.All(recognizer.Sizes, size =>
        {
            Assert.InRange(size.Width, 1, 600);
            Assert.InRange(size.Height, 1, 600);
        });
    }

    [Fact]
    public void Recognisers_take_large_sheets_unless_they_say_otherwise()
    {
        ITextRecognizer recognizer = new Measuring(0);
        Assert.Equal(0, recognizer.MaxImageSize);

        ITextRecognizer tesseract = new OutlineText.Tesseract.TesseractCliRecognizer();
        Assert.Equal(16000, tesseract.MaxImageSize);
    }

    private sealed class Measuring(int maxImageSize) : ITextRecognizer
    {
        public List<(int Width, int Height)> Sizes { get; } = [];

        public int MaxImageSize => maxImageSize;

        public Task<IReadOnlyList<RecognizedWord>> RecognizeAsync(GrayImage image, CancellationToken cancellationToken = default)
        {
            Sizes.Add((image.Width, image.Height));
            return Task.FromResult<IReadOnlyList<RecognizedWord>>([]);
        }
    }
}
