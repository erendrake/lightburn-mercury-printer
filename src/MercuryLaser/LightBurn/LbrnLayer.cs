using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>One LightBurn layer: its settings, and the outlines of every shape on it.</summary>
public sealed class LbrnLayer
{
    /// <summary>The layer number shapes refer to (CutIndex).</summary>
    public int Index { get; init; }

    public string Name { get; init; } = "";

    /// <summary>As stored in the file: Cut (Line), Scan (Fill), Offset (Offset Fill), Image, Tool.</summary>
    public string Mode { get; init; } = "Cut";

    /// <summary><see cref="Mode"/>, understood. The one place the file's words are read.</summary>
    public LayerKind Kind => Mode switch
    {
        "Cut" => LayerKind.Line,
        "Scan" => LayerKind.Fill,
        "Offset" => LayerKind.OffsetFill,
        "Image" => LayerKind.Image,
        "Tool" => LayerKind.Tool,
        _ => LayerKind.Unknown,
    };

    /// <summary>Fill and Offset Fill layers are engraved; their line interval sets the resolution.</summary>
    public bool IsFill => Kind is LayerKind.Fill or LayerKind.OffsetFill;

    /// <summary>Max Power, percent.</summary>
    public double Power { get; init; }

    /// <summary>
    /// The speed LightBurn stores: always millimetres per second, whatever units its
    /// window shows (mm/min, inches).
    /// </summary>
    public double Speed { get; init; }

    public int Passes { get; init; } = 1;

    /// <summary>Position in LightBurn's layer list. Lower runs first.</summary>
    public int Priority { get; init; }

    /// <summary>The layer's Output switch.</summary>
    public bool Output { get; init; } = true;

    /// <summary>
    /// Fill line interval in millimetres (LightBurn shows it as Line Interval and as DPI = 25.4 / interval).
    /// LightBurn leaves it out of the file when it is the default, <see cref="DefaultIntervalMm"/>.
    /// </summary>
    public double IntervalMm { get; init; } = DefaultIntervalMm;

    /// <summary>LightBurn's default line interval: 0.1 mm, which is 254 DPI.</summary>
    public const double DefaultIntervalMm = 0.1;

    /// <summary>LightBurn's PPI switch (enablePPI). Off by default.</summary>
    public bool PpiEnabled { get; init; }

    /// <summary>Pulses per inch, only meaningful when <see cref="PpiEnabled"/>. LightBurn's default is 200.</summary>
    public double Ppi { get; init; } = 200;

    /// <summary>LightBurn's frequency override switch (overrideFrequency). Off by default.</summary>
    public bool FrequencyOverridden { get; init; }

    /// <summary>Laser frequency in Hz, only meaningful when <see cref="FrequencyOverridden"/>. LightBurn's default is 20000.</summary>
    public double FrequencyHz { get; init; } = 20000;

    /// <summary>Outlines in workspace millimetres, curves already flattened.</summary>
    public List<Subpath> Paths { get; } = [];
}
