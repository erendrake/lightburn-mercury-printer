namespace MercuryLaser.Geometry;

/// <summary>
/// A picture where every pixel has its own burn level, for the laser's 3D mode: 0 is no
/// burn and <see cref="FullLevel"/> is the pen's full power. One byte per pixel.
/// </summary>
public sealed class DepthBitmap
{
    /// <summary>The deepest level. The old driver counts 200 levels, 0 to 199 (3DSTAMP_LEVEL in its INI).</summary>
    public const byte FullLevel = 199;

    private readonly byte[] _levels;

    public DepthBitmap(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("A bitmap needs a positive size.");
        Width = width;
        Height = height;
        _levels = new byte[checked(width * height)];
    }

    public int Width { get; }
    public int Height { get; }

    public byte this[int x, int y] => _levels[y * Width + x];

    public ReadOnlySpan<byte> Row(int y) => _levels.AsSpan(y * Width, Width);

    /// <summary>Burns a pixel at least this deep. Where two things overlap, the deeper one wins.</summary>
    public void Deepen(int x, int y, byte level)
    {
        ref byte current = ref _levels[y * Width + x];
        if (level > current) current = level;
    }

    /// <summary>Adds an ordinary burn-or-not picture of the same size, at full level.</summary>
    public void DeepenWhereSet(MonoBitmap dots)
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (dots[x, y]) Deepen(x, y, FullLevel);
            }
        }
    }
}
