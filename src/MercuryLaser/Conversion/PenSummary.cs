using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>One row of a job's pen list: what a pen is set to and what it will do.</summary>
/// <param name="Number">The laser pen, 1 to 16.</param>
/// <param name="Name">The LightBurn layer name, or the pen name from the settings file.</param>
/// <param name="Kind">The LightBurn layer mode (Line, Fill), or the pen's color for a printout.</param>
/// <param name="Power">0 to 100.</param>
/// <param name="Speed">Percent of the laser's top speed, 0.1 to 100. The laser's own panel shows this number.</param>
/// <param name="Passes">How many times the work is repeated.</param>
/// <param name="Work">In words: "cut 2 path(s)", "engrave 84.4 x 76.5 mm", or "not used".</param>
/// <param name="Color">The layer's or pen's color, for showing next to the row. Null if unknown.</param>
/// <param name="SpeedMmPerSecond">The speed in millimetres per second, as LightBurn stores it. Null when the speed was typed as a percent.</param>
public sealed record PenSummary(
    int Number, string Name, string Kind, double Power, double Speed, int Passes, string Work, Rgb? Color,
    double? SpeedMmPerSecond = null)
{
    /// <summary>The real speed as a number in <paramref name="unit"/>, or "-" when the pen has none.</summary>
    public string SpeedIn(SpeedUnit unit) => SpeedMmPerSecond is double speed ? unit.Number(speed) : "-";

    /// <summary>False for a pen that is defined but has nothing to cut or engrave in this job.</summary>
    public bool IsUsed => Work != NotUsed;

    public const string NotUsed = "not used";
}
