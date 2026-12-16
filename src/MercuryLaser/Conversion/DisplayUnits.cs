namespace MercuryLaser.Conversion;

/// <summary>
/// The units LightBurn shows speeds and distances in, so the report, notes and window
/// use the same numbers the person sees there. They never change the job itself.
/// </summary>
public sealed record DisplayUnits(SpeedUnit Speed, DistanceUnit Distance)
{
    /// <summary>The units LightBurn's file stores: mm/s and mm. Used when LightBurn has not said.</summary>
    public static readonly DisplayUnits Default = new(SpeedUnit.MillimetresPerSecond, DistanceUnit.Millimetres);

    /// <summary>
    /// Units from LightBurn's API names, either of which may be missing or unknown. The
    /// part not known is left at <see cref="Default"/>. Null when neither is known.
    /// </summary>
    public static DisplayUnits? FromApiNames(string? speed, string? distance)
    {
        SpeedUnit? speedUnit = SpeedUnit.FromApiName(speed);
        DistanceUnit? distanceUnit = DistanceUnit.FromApiName(distance);
        if (speedUnit is null && distanceUnit is null) return null;
        return new DisplayUnits(speedUnit ?? Default.Speed, distanceUnit ?? Default.Distance);
    }
}
