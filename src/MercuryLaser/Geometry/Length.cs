namespace MercuryLaser.Geometry;

/// <summary>Millimetres, inches and pixels. The program works in millimetres; a job counts pixels at its DPI, which is per inch.</summary>
public static class Length
{
    public const double MillimetresPerInch = 25.4;

    /// <summary>A length in millimetres as pixels at <paramref name="dpi"/>. Not rounded.</summary>
    public static double Pixels(double mm, int dpi) => mm * dpi / MillimetresPerInch;

    /// <summary>A length in pixels at <paramref name="dpi"/> as millimetres.</summary>
    public static double Millimetres(double pixels, int dpi) => pixels * MillimetresPerInch / dpi;
}
