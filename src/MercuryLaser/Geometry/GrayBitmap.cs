namespace MercuryLaser.Geometry;

/// <summary>
/// A picture with one byte per pixel: the level the laser is sent in 3D (stamp) mode.
/// 0 is no burn, the same as a blank pixel in a <see cref="MonoBitmap"/>: the old driver
/// sends 0 for white.
/// </summary>
public sealed class GrayBitmap(int width, int height)
{
    private readonly byte[] _levels = width > 0 && height > 0
        ? new byte[width * height]
        : throw new ArgumentException("A bitmap needs a positive size.");

    public int Width { get; } = width;
    public int Height { get; } = height;

    public byte this[int x, int y]
    {
        get => _levels[Index(x, y)];
        set => _levels[Index(x, y)] = value;
    }

    /// <summary>Sets a box of pixels to one level, up to but not including <paramref name="right"/> and <paramref name="bottom"/>.</summary>
    public void Fill(int left, int top, int right, int bottom, byte level)
    {
        for (int y = top; y < bottom; y++)
        {
            for (int x = left; x < right; x++) this[x, y] = level;
        }
    }

    /// <summary>One row, left to right, one byte per pixel.</summary>
    public ReadOnlySpan<byte> Row(int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        return _levels.AsSpan(y * Width, Width);
    }

    /// <summary>Burns a pixel at least this deep. Where two things overlap, the deeper one wins.</summary>
    public void Deepen(int x, int y, byte level)
    {
        if (level > this[x, y]) this[x, y] = level;
    }

    /// <summary>Adds an ordinary burn-or-not picture of the same size, all at one level.</summary>
    public void DeepenWhereSet(MonoBitmap dots, byte level)
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (dots[x, y]) Deepen(x, y, level);
            }
        }
    }

    /// <summary>Where this picture burns at all.</summary>
    public MonoBitmap Inked()
    {
        MonoBitmap inked = new(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (this[x, y] != 0) inked.Set(x, y);
            }
        }
        return inked;
    }

    /// <summary>A copy of some of the rows, at full width.</summary>
    public GrayBitmap Rows(RowRange rows)
    {
        if (rows.First < 0 || rows.Count <= 0 || rows.First + rows.Count > Height)
            throw new ArgumentOutOfRangeException(nameof(rows), "The rows must lie inside the bitmap.");
        GrayBitmap copy = new(Width, rows.Count);
        _levels.AsSpan(rows.First * Width, rows.Count * Width).CopyTo(copy._levels);
        return copy;
    }

    private int Index(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}) is outside the {Width} x {Height} picture.");
        return y * Width + x;
    }
}
