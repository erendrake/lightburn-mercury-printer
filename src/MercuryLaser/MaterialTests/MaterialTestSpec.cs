namespace MercuryLaser.MaterialTests;

/// <summary>
/// Everything on the Material test window, by LightBurn's names. Speeds are mm/s and sizes are
/// millimetres whatever units the window shows. The starting values are LightBurn's own.
/// </summary>
public sealed record MaterialTestSpec
{
    /// <summary>Burned under the test, for the name of the material. May be empty.</summary>
    public string Title { get; init; } = "";

    public MaterialTestAxis Rows { get; init; } = new(10, MaterialTestParam.Speed, 5, 50, 5);
    public MaterialTestAxis Columns { get; init; } = new(10, MaterialTestParam.Power, 10, 100, 5);

    /// <summary>The space between squares.</summary>
    public double GapMm { get; init; } = 2;

    /// <summary>The middle of the whole test, from the left edge of the table.</summary>
    public double CenterXmm { get; init; } = 299;

    /// <summary>The middle of the whole test, from the front edge of the table.</summary>
    public double CenterYmm { get; init; } = 205;

    public MaterialTestMode Mode { get; init; } = MaterialTestMode.Line;

    /// <summary>The speed of every square, unless the rows or columns change it.</summary>
    public double SpeedMmPerSecond { get; init; } = 100;

    /// <summary>The power of every square in percent, unless the rows or columns change it.</summary>
    public double Power { get; init; } = 20;

    /// <summary>The passes of every square, unless the rows or columns change them.</summary>
    public int Passes { get; init; } = 1;

    /// <summary>
    /// The resolution of filled squares. 250 is what a Fill layer gets with LightBurn's own line
    /// interval of 0.1 mm. Line work uses the resolution from the settings, as LightBurn files do.
    /// </summary>
    public int FillDpi { get; init; } = 250;

    /// <summary>
    /// Burn filled squares in 3D mode when that takes fewer jobs, which is what makes a big grid one
    /// job. The powers may burn a little lighter than an ordinary fill (experiment 26 is open).
    /// </summary>
    public bool Use3D { get; init; } = true;

    public MaterialTestLayer Text { get; init; } = new(true, 60, 25);
    public MaterialTestLayer Border { get; init; } = new(false, 60, 25);
}
