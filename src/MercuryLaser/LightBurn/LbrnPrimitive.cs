namespace MercuryLaser.LightBurn;

/// <summary>One segment of a LightBurn path, joining two of its points by index.</summary>
/// <param name="Kind">'L' for a straight line, 'B' for a cubic Bezier.</param>
internal readonly record struct LbrnPrimitive(char Kind, int From, int To)
{
    public bool IsCurve => Kind == 'B';
}
