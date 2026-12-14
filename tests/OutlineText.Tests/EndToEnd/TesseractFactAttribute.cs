using System.Diagnostics;
using Xunit;

namespace OutlineText.Tests.EndToEnd;

/// <summary>A test that needs Tesseract with German; skipped where it is not installed.</summary>
public sealed class TesseractFactAttribute : FactAttribute
{
    private static readonly Lazy<bool> Available = new(() =>
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("tesseract", "--list-langs")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });

            if (process is null)
            {
                return false;
            }

            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            process.WaitForExit();

            return output.Split('\n').Any(l => l.Trim() == "deu");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    });

    public TesseractFactAttribute()
    {
        if (!Available.Value)
        {
            Skip = "Tesseract with German (tesseract-ocr-deu) is not installed.";
        }
    }
}
