namespace OutlineText.Rendering;

/// <summary>An 8 bit grayscale image, white background and black ink, as text recognisers like it.</summary>
public sealed class GrayImage
{
    public GrayImage(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Width = width;
        Height = height;
        Pixels = new byte[width * height];
        Array.Fill(Pixels, (byte)255);
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Row by row, 0 is black, 255 white.</summary>
    public byte[] Pixels { get; }

    public byte this[int x, int y]
    {
        get => Pixels[y * Width + x];
        set => Pixels[y * Width + x] = value;
    }

    /// <summary>Writes the image as binary PGM - tiny, lossless and read by Tesseract and Leptonica.</summary>
    public void WritePgm(Stream stream)
    {
        var header = System.Text.Encoding.ASCII.GetBytes($"P5\n{Width} {Height}\n255\n");
        stream.Write(header);
        stream.Write(Pixels);
    }

    public void SavePgm(string path)
    {
        using var file = File.Create(path);
        WritePgm(file);
    }
}
