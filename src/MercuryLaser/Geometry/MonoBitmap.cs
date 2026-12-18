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

    /// <summary>
    /// The runs of rows that have something to burn, top to bottom. Blank rows separate
    /// them, so two boxes one behind the other come out as two bands.
    /// </summary>
    public List<RowRange> InkedBands()
    {
        List<RowRange> bands = [];
        int start = -1;
        for (int y = 0; y <= Height; y++)
        {
            bool inked = y < Height && Row(y).IndexOfAnyExcept((byte)0) >= 0;
            if (inked && start < 0) start = y;
            if (inked || start < 0) continue;
            bands.Add(new RowRange(start, y - start));
            start = -1;
        }
        return bands;
    }

    /// <summary>A copy of some of the rows, at full width.</summary>
    public MonoBitmap Rows(RowRange rows)
    {
        if (rows.First < 0 || rows.Count <= 0 || rows.First + rows.Count > Height)
            throw new ArgumentOutOfRangeException(nameof(rows), "The rows must lie inside the bitmap.");
        MonoBitmap copy = new(Width, rows.Count);
        Bits.AsSpan(rows.First * Stride, rows.Count * Stride).CopyTo(copy.Bits);
        return copy;
    }

    /// <summary>A bitmap with every pixel set.</summary>
    public static MonoBitmap Solid(int width, int height)
    {
        MonoBitmap bitmap = new(width, height);
        for (int y = 0; y < height; y++) bitmap.SetRun(y, 0, width - 1);
        return bitmap;
    }
}
