using System.Globalization;
using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>
/// A unit LightBurn shows speeds in. LightBurn's file always stores mm/s; this is only
/// for showing a speed the way the person sees it in LightBurn.
/// </summary>
/// <param name="Label">LightBurn's API name for the unit, which is also what we show: "mm/s", "mm/min", "in/s", "in/min".</param>
/// <param name="PerMillimetrePerSecond">How many of this unit make 1 mm/s.</param>
/// <param name="Format">Number format: enough decimals to tell neighbouring laser speed steps apart.</param>
public sealed record SpeedUnit(string Label, double PerMillimetrePerSecond, string Format)
{
    public static readonly SpeedUnit MillimetresPerSecond = new("mm/s", 1, "0.#");
    public static readonly SpeedUnit MillimetresPerMinute = new("mm/min", 60, "0");
    public static readonly SpeedUnit InchesPerSecond = new("in/s", 1 / Length.MillimetresPerInch, "0.##");
    public static readonly SpeedUnit InchesPerMinute = new("in/min", 60 / Length.MillimetresPerInch, "0.#");

    /// <summary>Every unit LightBurn's API names (GET /api/units, "units").</summary>
    public static readonly IReadOnlyList<SpeedUnit> All =
        [MillimetresPerSecond, MillimetresPerMinute, InchesPerSecond, InchesPerMinute];

    /// <summary>The unit for one of LightBurn's API names, or null for anything else.</summary>
    public static SpeedUnit? FromApiName(string? name) =>
        All.FirstOrDefault(unit => string.Equals(unit.Label, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>A speed in mm/s as a number in this unit, without the unit.</summary>
    public string Number(double mmPerSecond) =>
        (mmPerSecond * PerMillimetrePerSecond).ToString(Format, CultureInfo.CurrentCulture);

    /// <summary>A speed in mm/s written in this unit, for example "6000 mm/min".</summary>
    public string Write(double mmPerSecond) => $"{Number(mmPerSecond)} {Label}";
}
