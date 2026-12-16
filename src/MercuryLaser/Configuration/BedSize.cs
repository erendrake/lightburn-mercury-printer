using System.Globalization;
using MercuryLaser.Machine;

namespace MercuryLaser.Configuration;

/// <summary>
/// The bed the work goes on, typed in inches on the Settings page because that is how the
/// laser is marked and what dad works in. Inside the program everything stays in
/// millimetres (<see cref="LaserSettings.WorkspaceWidthMm"/> and
/// <see cref="LaserSettings.WorkspaceHeightMm"/>).
///
/// The bed is taken to start at the laser's home corner (back left), so a smaller bed only
/// moves the right and front edges in. It can be no bigger than the head's travel.
/// </summary>
public static class BedSize
{
    public const double MillimetresPerInch = 25.4;

    /// <summary>
    /// Reads inches the way they are written on a tape measure: 24, 24.5, 24 1/2 or 1/2,
    /// with or without a trailing ", in or inches.
    /// </summary>
    public static bool TryParseInches(string text, out double inches)
    {
        inches = 0;
        string compact = text.Trim().ToLowerInvariant();
        foreach (string unit in new[] { "inches", "inch", "in", "\"" })
        {
            if (!compact.EndsWith(unit, StringComparison.Ordinal)) continue;
            compact = compact[..^unit.Length].TrimEnd();
            break;
        }

        string[] parts = compact.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (parts.Length)
        {
            case 1:
                return TryNumber(parts[0], out inches) || TryFraction(parts[0], out inches);
            case 2:
                if (!TryNumber(parts[0], out double whole) || !TryFraction(parts[1], out double part)) return false;
                inches = whole + part;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Reads a typed width and depth. Returns what is wrong, written for the person typing,
    /// or null with both sizes in inches.
    /// </summary>
    public static string? Read(string widthText, string depthText, out double widthInches, out double depthInches)
    {
        depthInches = 0;
        if (!TryParseInches(widthText, out widthInches))
            return "Type the bed's width in inches, like 24 or 24 1/2.";
        if (!TryParseInches(depthText, out depthInches))
            return "Type the bed's depth in inches, like 18 or 17 1/2.";
        return Mistake(widthInches, depthInches);
    }

    /// <summary>What is wrong with a bed size, or null when the laser can reach all of it.</summary>
    public static string? Mistake(double widthInches, double depthInches)
    {
        if (widthInches <= 0 || depthInches <= 0) return "The bed's width and depth must both be more than 0.";

        double maxWidth = MercuryMachine.TableXmm / MillimetresPerInch;
        double maxDepth = MercuryMachine.TableYmm / MillimetresPerInch;
        if (widthInches * MillimetresPerInch > MercuryMachine.TableXmm + 0.01
            || depthInches * MillimetresPerInch > MercuryMachine.TableYmm + 0.01)
        {
            return $"The laser can only reach {Format(maxWidth)} inches wide by {Format(maxDepth)} inches deep. " +
                   "Type a bed that fits in that.";
        }
        return null;
    }

    /// <summary>A size in millimetres as inches for a person: at most two decimals, no trailing zeros.</summary>
    public static string InchesFromMillimetres(double millimetres) => Format(millimetres / MillimetresPerInch);

    /// <summary>A bed in millimetres described in inches, like "24 x 12 in".</summary>
    public static string Describe(double widthMm, double depthMm) =>
        $"{InchesFromMillimetres(widthMm)} x {InchesFromMillimetres(depthMm)} in";

    private static string Format(double inches) => Math.Round(inches, 2).ToString("0.##", CultureInfo.InvariantCulture);

    private static bool TryNumber(string text, out double value) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);

    private static bool TryFraction(string text, out double value)
    {
        value = 0;
        string[] halves = text.Split('/');
        if (halves.Length != 2
            || !int.TryParse(halves[0], NumberStyles.None, CultureInfo.InvariantCulture, out int top)
            || !int.TryParse(halves[1], NumberStyles.None, CultureInfo.InvariantCulture, out int bottom)
            || bottom == 0)
        {
            return false;
        }
        value = (double)top / bottom;
        return true;
    }
}
