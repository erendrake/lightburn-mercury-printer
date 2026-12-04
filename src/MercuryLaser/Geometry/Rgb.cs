using System.Globalization;

namespace MercuryLaser.Geometry;

/// <summary>A plain color: a drawn shape's color in a printout, or a LightBurn layer's color.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public bool IsWhite => R == 255 && G == 255 && B == 255;

    /// <summary>Squared distance in RGB space. Only good for "which is nearest".</summary>
    public int DistanceTo(Rgb other) =>
        (R - other.R) * (R - other.R) + (G - other.G) * (G - other.G) + (B - other.B) * (B - other.B);

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    /// <summary>Parses #RRGGBB or #AARRGGBB. Returns null for fully transparent.</summary>
    public static Rgb? Parse(string text)
    {
        string s = text.Trim();
        if (!s.StartsWith('#') || (s.Length != 7 && s.Length != 9))
            throw new NotSupportedException($"Color \"{text}\" is not a plain RGB color.");
        int offset = s.Length == 9 ? 3 : 1;
        if (s.Length == 9 && byte.Parse(s.AsSpan(1, 2), NumberStyles.HexNumber) == 0) return null;
        return new Rgb(
            byte.Parse(s.AsSpan(offset, 2), NumberStyles.HexNumber),
            byte.Parse(s.AsSpan(offset + 2, 2), NumberStyles.HexNumber),
            byte.Parse(s.AsSpan(offset + 4, 2), NumberStyles.HexNumber));
    }
}
