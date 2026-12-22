using System.Globalization;
using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>
/// A unit LightBurn shows distances in. Everything here works in millimetres (the file
/// and the API's sizes are always millimetres); this is only for showing a size the way
/// the person sees it in LightBurn.
/// </summary>
/// <param name="Label">LightBurn's API name for the unit, which is also what we show: "mm" or "in".</param>
/// <param name="PerMillimetre">How many of this unit make 1 mm.</param>
/// <param name="Format">Number format: about a tenth of a millimetre either way.</param>
public sealed record DistanceUnit(string Label, double PerMillimetre, string Format)
{
    public static readonly DistanceUnit Millimetres = new("mm", 1, "0.#");
    public static readonly DistanceUnit Inches = new("in", 1 / Length.MillimetresPerInch, "0.##");

    /// <summary>Every unit LightBurn's API names (GET /api/units, "distance_units").</summary>
    public static readonly IReadOnlyList<DistanceUnit> All = [Millimetres, Inches];

    /// <summary>
    /// The unit for one of LightBurn's API names, or null for anything else. "inch" and
    /// "inches" are taken too, because /api/project gives a label meant for the screen.
    /// </summary>
    public static DistanceUnit? FromApiName(string? name) =>
        name?.Trim().ToLowerInvariant() switch
        {
            "mm" => Millimetres,
            "in" or "inch" or "inches" => Inches,
            _ => null,
        };

    /// <summary>A length in millimetres as a number in this unit, without the unit.</summary>
    public string Number(double mm) => (mm * PerMillimetre).ToString(Format, CultureInfo.CurrentCulture);

    /// <summary>A length in millimetres written in this unit, for example "1.5 in".</summary>
    public string Write(double mm) => $"{Number(mm)} {Label}";

    /// <summary>A small length in millimetres, such as a kerf, with enough digits to see it: "0.075 mm".</summary>
    public string WriteFine(double mm) =>
        $"{(mm * PerMillimetre).ToString("0.####", CultureInfo.CurrentCulture)} {Label}";

    /// <summary>A width and height in millimetres, for example "25 x 18.03 in".</summary>
    public string Size(double widthMm, double heightMm) => $"{Number(widthMm)} x {Number(heightMm)} {Label}";
}
