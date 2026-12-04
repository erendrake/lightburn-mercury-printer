namespace MercuryLaser.Geometry;

/// <summary>
/// A 1-bit picture: 1 = burn. Rows are packed 8 pixels to a byte with the leftmost
/// pixel in the top bit, which is the layout the laser's engraving rows use.
/// </summary>
public sealed class MonoBitmap
{
    public MonoBitmap(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("A bitmap needs a positive size.");
        Width = width;
        Height = height;
        Stride = (width + 7) / 8;
        Bits = new byte[Stride * height];
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>Bytes per row.</summary>
    public int Stride { get; }

    /// <summary>All rows, top to bottom, <see cref="Stride"/> bytes each.</summary>
    public byte[] Bits { get; }

    public bool this[int x, int y] => (Bits[y * Stride + x / 8] & (0x80 >> (x % 8))) != 0;

    public void Set(int x, int y) => Bits[y * Stride + x / 8] |= (byte)(0x80 >> (x % 8));

    /// <summary>Sets every pixel from <paramref name="fromX"/> to <paramref name="toX"/> inclusive on one row.</summary>
    public void SetRun(int y, int fromX, int toX)
    {
        for (int x = fromX; x <= toX; x++) Set(x, y);
    }

    public ReadOnlySpan<byte> Row(int y) => Bits.AsSpan(y * Stride, Stride);

    /// <summary>A bitmap with every pixel set.</summary>
    public static MonoBitmap Solid(int width, int height)
    {
        MonoBitmap bitmap = new(width, height);
        for (int y = 0; y < height; y++) bitmap.SetRun(y, 0, width - 1);
        return bitmap;
    }
}
