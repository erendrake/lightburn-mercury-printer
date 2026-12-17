namespace MercuryLaser.Geometry;

/// <summary>
/// A picture with one byte per pixel: the level the laser is sent in 3D (stamp) mode.
/// 0 is taken to mean no burn, the same as a blank pixel in a <see cref="MonoBitmap"/>.
/// That is a guess from the driver's code (white is level 0 there), not tried on the laser.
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

    /// <summary>One row, left to right, one byte per pixel.</summary>
    public ReadOnlySpan<byte> Row(int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        return _levels.AsSpan(y * Width, Width);
    }

    private int Index(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}) is outside the {Width} x {Height} picture.");
        return y * Width + x;
    }
}
