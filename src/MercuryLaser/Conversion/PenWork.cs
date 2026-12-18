using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>
/// Everything one laser pen has to do, in page pixels (top-left origin, Y down).
/// The readers for each kind of drawing produce these; <see cref="JobBuilder"/> turns them into a job.
/// </summary>
public sealed class PenWork
{
    public string Name { get; init; } = "";

    /// <summary>Shown in the report: a color, or the LightBurn layer mode.</summary>
    public string Detail { get; init; } = "";

    /// <summary>0 to 100.</summary>
    public double Power { get; init; }

    /// <summary>Percent of the laser's top speed, 0.1 to 100. This is what the job carries.</summary>
    public double Speed { get; init; }

    /// <summary>
    /// The same speed in millimetres per second, when the drawing gave a real speed
    /// (LightBurn does). Null when the speed was typed as a percent. Only for showing.
    /// </summary>
    public double? SpeedMmPerSecond { get; init; }

    public int Passes { get; init; } = 1;

    /// <summary>The layer's or pen's color, shown next to it in the window. Null if unknown.</summary>
    public Rgb? Color { get; init; }

    public List<FillRegion> Fills { get; } = [];
    public List<List<Point2>> Cuts { get; } = [];

    /// <summary>Pictures engraved as dots, together with the fills.</summary>
    public List<PlacedImage> Images { get; } = [];

    /// <summary>True when the pen engraves anything: fills or pictures.</summary>
    public bool Engraves => Fills.Count > 0 || Images.Count > 0;

    public bool HasWork => Engraves || Cuts.Count > 0;
}
