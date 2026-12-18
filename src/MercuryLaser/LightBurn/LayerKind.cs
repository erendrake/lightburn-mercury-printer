namespace MercuryLaser.LightBurn;

/// <summary>What LightBurn does with a layer, by the names its window uses.</summary>
public enum LayerKind
{
    /// <summary>Cut along the lines. "Cut" in the file.</summary>
    Line,

    /// <summary>Engrave the inside of closed shapes. "Scan" in the file.</summary>
    Fill,

    /// <summary>The same, following the shape's outline. "Offset" in the file. Engraved here as a plain Fill.</summary>
    OffsetFill,

    /// <summary>Pictures.</summary>
    Image,

    /// <summary>LightBurn's own guide layers, never sent.</summary>
    Tool,

    /// <summary>Something this program has not seen.</summary>
    Unknown,
}
