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

    /// <summary>The transform that undoes this one.</summary>
    /// <exception cref="InvalidOperationException">This transform flattens everything onto a line or a point.</exception>
    public Affine Inverse()
    {
        double determinant = M11 * M22 - M12 * M21;
        if (Math.Abs(determinant) < 1e-12) throw new InvalidOperationException("This transform cannot be undone: it has no area.");
        double m11 = M22 / determinant, m12 = -M12 / determinant;
        double m21 = -M21 / determinant, m22 = M11 / determinant;
        return new Affine(m11, m12, m21, m22, -(Dx * m11 + Dy * m21), -(Dx * m12 + Dy * m22));
    }

    /// <summary>Scales by <paramref name="sx"/> and <paramref name="sy"/>, then moves by <paramref name="dx"/>, <paramref name="dy"/>.</summary>
    public static Affine ScaleThenMove(double sx, double sy, double dx, double dy) => new(sx, 0, 0, sy, dx, dy);

    /// <summary>Parses six numbers separated by spaces or commas.</summary>
    public static Affine Parse(string text)
    {
        double[] v = text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)
                         .Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        if (v.Length != 6) throw new InvalidDataException($"Bad transform \"{text}\".");
        return new Affine(v[0], v[1], v[2], v[3], v[4], v[5]);
    }
}
