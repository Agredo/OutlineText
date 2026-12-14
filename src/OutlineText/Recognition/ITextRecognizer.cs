using OutlineText.Geometry;
using OutlineText.Rendering;

namespace OutlineText.Recognition;

/// <summary>A word a recogniser read in an image, with its box in pixels.</summary>
public sealed record RecognizedWord(string Text, Rect Box, double Confidence);

/// <summary>
/// Reads words from an image: the OCR engine OutlineText leans on. OutlineText hands it clean, straight
/// lines of black text on white, one under the other, so any engine that handles a plain block of text
/// will do - Tesseract, the Windows OCR, a cloud service.
/// </summary>
public interface ITextRecognizer
{
    /// <summary>
    /// The largest width and height, in pixels, of an image the recogniser accepts. Taller pages are
    /// spread over several sheets, and a line wider than this is drawn smaller. Tesseract takes far
    /// more than a page needs; the Windows OCR stops at <c>OcrEngine.MaxImageDimension</c>.
    /// </summary>
    int MaxImageSize => 16000;

    Task<IReadOnlyList<RecognizedWord>> RecognizeAsync(GrayImage image, CancellationToken cancellationToken = default);
}
