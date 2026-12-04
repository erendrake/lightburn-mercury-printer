using System.Globalization;

namespace MercuryLaser.Geometry;

/// <summary>
/// A 2D transform, six numbers in the order both XPS and LightBurn write them:
/// x' = x*M11 + y*M21 + Dx,  y' = x*M12 + y*M22 + Dy.
/// </summary>
public readonly record struct Affine(double M11, double M12, double M21, double M22, double Dx, double Dy)
{
    public static readonly Affine Identity = new(1, 0, 0, 1, 0, 0);

    public Point2 Apply(double x, double y) =>
        new(x * M11 + y * M21 + Dx, x * M12 + y * M22 + Dy);

    public Point2 Apply(Point2 point) => Apply(point.X, point.Y);

    /// <summary>This transform first, then <paramref name="outer"/>.</summary>
    public Affine Then(Affine outer) => new(
        M11 * outer.M11 + M12 * outer.M21, M11 * outer.M12 + M12 * outer.M22,
        M21 * outer.M11 + M22 * outer.M21, M21 * outer.M12 + M22 * outer.M22,
        Dx * outer.M11 + Dy * outer.M21 + outer.Dx, Dx * outer.M12 + Dy * outer.M22 + outer.Dy);

    /// <summary>Parses six numbers separated by spaces or commas.</summary>
    public static Affine Parse(string text)
    {
        double[] v = text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)
                         .Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        if (v.Length != 6) throw new InvalidDataException($"Bad transform \"{text}\".");
        return new Affine(v[0], v[1], v[2], v[3], v[4], v[5]);
    }
}
