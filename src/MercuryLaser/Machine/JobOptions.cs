namespace MercuryLaser.Machine;

/// <summary>
/// Choices about how a job is written that are not part of the drawing. Every property
/// defaults to what the old driver wrote, so a default instance changes nothing.
/// </summary>
public sealed record JobOptions
{
    /// <summary>The job's default options.</summary>
    public static readonly JobOptions Default = new();

    /// <summary>
    /// The <c>RS</c> value: bit (pen - 1) is set when that pen runs with air while engraving.
    /// 65535 is all 16 pens on, as the old driver writes it.
    /// </summary>
    public int AirMask { get; init; } = 65535;
}
