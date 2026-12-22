namespace MercuryLaser.Machine;

/// <summary>One pen's speed and power, in the units the job header uses.</summary>
/// <param name="SpeedTenths">Speed in 0.1% steps: 1 to 1000. Sent as VS.</param>
/// <param name="PowerPercent">Power in whole percent: 0 to 100. Sent as FS.</param>
public readonly record struct PenSetting(int SpeedTenths, int PowerPercent)
{
    /// <summary>What we send for pens a job does not use. Zero power does not turn the laser off, so nothing may select one (<see cref="ZeroPowerCheck"/>).</summary>
    public static readonly PenSetting Unused = new(500, 0);

    /// <summary>From the 0.1 to 100 speed and 0 to 100 power that people type.</summary>
    public static PenSetting FromPercent(double speed, double power) =>
        new(Math.Clamp((int)Math.Round(speed * 10), 1, 1000), (int)Math.Round(power));
}
