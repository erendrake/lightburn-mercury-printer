namespace MercuryLaser.Geometry;

/// <summary>A whole-pixel position on the page: pixels at the job DPI, top-left origin, Y down.</summary>
public readonly record struct PixelPoint(int X, int Y)
{
    public static implicit operator PixelPoint((int X, int Y) pair) => new(pair.X, pair.Y);
}
