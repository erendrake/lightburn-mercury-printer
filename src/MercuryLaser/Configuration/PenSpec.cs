namespace MercuryLaser.Configuration;

/// <summary>
/// One pen for XPS printouts: a drawing color and what the laser does for it.
/// Not used for LightBurn files, where each layer brings its own settings.
/// </summary>
public sealed class PenSpec
{
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#000000";
    public double Power { get; set; }
    public double Speed { get; set; }

    /// <summary>Outlines in this color are cut.</summary>
    public bool Cut { get; set; }

    /// <summary>Filled shapes in this color are engraved.</summary>
    public bool Engrave { get; set; }

    /// <summary>The pens used when there is no pattern.json, in its order: engraving first, the cut-out last.</summary>
    public static List<PenSpec> Defaults() =>
    [
        new() { Name = "engrave", Color = "#000000", Power = 40,  Speed = 100, Engrave = true },
        new() { Name = "text",    Color = "#00E000", Power = 30,  Speed = 100, Engrave = true },
        new() { Name = "score",   Color = "#0000FF", Power = 20,  Speed = 15,  Cut = true },
        new() { Name = "cut",     Color = "#FF0000", Power = 100, Speed = 2,   Cut = true },
    ];
}
