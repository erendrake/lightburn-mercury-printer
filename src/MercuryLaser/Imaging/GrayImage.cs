namespace MercuryLaser.Imaging;

/// <summary>
/// A picture as shades of gray, one byte per pixel: 0 is black, 255 is white.
/// Rows run top to bottom in the order the picture file stores them.
/// </summary>
public sealed class GrayImage
{
    public GrayImage(int width, int height)
        : this(width, height, new byte[CheckedSize(width, height)])
    {
    }

    /// <param name="pixels">Width x height bytes, row by row. Kept, not copied.</param>
    public GrayImage(int width, int height, byte[] pixels)
    {
        if (pixels.Length != CheckedSize(width, height))
            throw new ArgumentException("The pixel count does not match the size.", nameof(pixels));
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>All rows, top to bottom, <see cref="Width"/> bytes each.</summary>
    public byte[] Pixels { get; }

    public byte this[int x, int y]
    {
        get => Pixels[y * Width + x];
        set => Pixels[y * Width + x] = value;
    }

    private static int CheckedSize(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("A picture needs a positive size.");
        return checked(width * height);
    }
}
