namespace MercuryLaser.Conversion;

/// <summary>
/// How cuts are put in order. Layers (pens) always run in their listed order unless
/// <see cref="InnerFirst"/> is chosen. Follows LightBurn's Optimization Settings.
/// </summary>
public enum CutOrder
{
    /// <summary>Layer by layer, each layer's paths as drawn. LightBurn's "Cut inner shapes first" is off.</summary>
    AsListed,

    /// <summary>
    /// Layer by layer, and inside each layer the paths inside an outline before the outline.
    /// LightBurn's default: Order by Layer, then Cut inner shapes first.
    /// </summary>
    InnerFirstInEachLayer,

    /// <summary>Paths inside an outline before the outline, whatever their layer. LightBurn with Order by Layer off.</summary>
    InnerFirst,
}
