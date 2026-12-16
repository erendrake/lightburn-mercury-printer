using MercuryLaser.Configuration;
using MercuryLaser.Conversion;

namespace MercuryLaser.LightBurn.Api;

/// <summary>
/// Checks that the machine set up in LightBurn matches what this program expects.
///
/// A drawing's place on the table is worked out from the working-area size in the
/// settings file. If LightBurn's device has a different size, everything lands in the
/// wrong place, so that is the thing to catch. LightBurn's API reports the size and the
/// device's name. It does not report the origin corner; that comes from each saved file
/// instead (<see cref="LightBurnConverter.OriginOf"/>).
///
/// Units: LightBurn's documentation says distances come in the units the person works
/// in. In practice LightBurn 2.2.02 reports the working area in millimetres even when it
/// is set to inches (seen on Chris's PC: 635 x 458 with units "in"). So the size is read
/// as millimetres. If LightBurn says it works in inches, a size that is right when read
/// as inches is accepted too, in case another version follows the documentation.
/// </summary>
public static class MachineSetupCheck
{
    /// <summary>Sizes this close are treated as the same. Covers rounding of a size given in inches.</summary>
    public const double ToleranceMm = 1.0;

    private const double MillimetresPerInch = 25.4;

    /// <param name="shownIn">The unit to write sizes in: LightBurn's, when known. Null means mm.</param>
    /// <returns>What is wrong and how to fix it, or null when nothing is known to be wrong.</returns>
    public static string? Problem(LightBurnDeviceInfo? device, LaserSettings settings, DistanceUnit? shownIn = null)
    {
        DistanceUnit unit = shownIn ?? DistanceUnit.Millimetres;
        if (device?.Width is not double width || device.Height is not double height) return null;

        double expectedWidth = settings.WorkspaceWidthMm;
        double expectedHeight = settings.WorkspaceHeightMm;

        bool rightInMillimetres = Near(width, expectedWidth) && Near(height, expectedHeight);
        bool rightInInches = WorksInInches(device)
                             && Near(width * MillimetresPerInch, expectedWidth)
                             && Near(height * MillimetresPerInch, expectedHeight);
        if (rightInMillimetres || rightInInches) return null;

        string name = device.Name.Length > 0 ? $" \"{device.Name}\"" : "";
        return $"LightBurn's machine{name} is set to {unit.Size(width, height)}. " +
               $"It should be {unit.Size(expectedWidth, expectedHeight)}, the bed size in Laser Send's Settings, " +
               "or the work will land in the wrong place. " +
               "Fix it in LightBurn: Edit, Device Settings.";
    }

    private static bool WorksInInches(LightBurnDeviceInfo device) =>
        device.DistanceUnits.Trim().ToLowerInvariant() is "in" or "inch" or "inches";

    private static bool Near(double actual, double expected) => Math.Abs(actual - expected) <= ToleranceMm;
}
