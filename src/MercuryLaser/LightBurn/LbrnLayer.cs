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
    public LayerKind Kind => KindOf(Mode);

    /// <summary>What a layer's type in the file means.</summary>
    public static LayerKind KindOf(string? mode) => mode switch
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
    /// For an Image layer this is 25.4 / its DPI setting.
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

    /// <summary>
    /// LightBurn's Kerf Offset in millimetres: how far a Line layer's cut moves off the drawn line,
    /// outward when positive and inward when negative. Holes move the other way. 0 is off.
    /// </summary>
    public double KerfMm { get; init; }

    /// <summary>Min Power, percent. Image layers use it for white in Grayscale mode.</summary>
    public double MinPower { get; init; }

    /// <summary>
    /// An Image layer's Image Mode as LightBurn stores it (ditherMode): "stucki", "dithered", ...
    /// Null when the file leaves it out, which LightBurn does for its default.
    /// </summary>
    public string? ImageMode { get; init; }

    /// <summary>Outlines in workspace millimetres, curves already flattened.</summary>
    public List<Subpath> Paths { get; } = [];

    /// <summary>The pictures on this layer.</summary>
    public List<LbrnImage> Images { get; } = [];

    /// <summary>True when the layer has anything on it at all.</summary>
    public bool HasShapes => Paths.Count > 0 || Images.Count > 0;
}
