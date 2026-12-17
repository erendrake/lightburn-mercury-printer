namespace MercuryLaser.LightBurn;

/// <summary>What we take from a LightBurn project file.</summary>
public sealed class LbrnProject
{
    /// <summary>The LightBurn version that saved the file.</summary>
    public string AppVersion { get; init; } = "";

    /// <summary>
    /// The LightBurn device the file was saved with. "No Machine" when LightBurn had no
    /// device set up. Empty for files that do not say (older LightBurn versions).
    /// </summary>
    public string DeviceName { get; init; } = "";

    /// <summary>
    /// The names of the pages in the file, in order. LightBurn 2.2 files can hold several
    /// pages (the tabs along the bottom of its window). Files from before pages existed
    /// have none listed, which means one page. The shapes of every page are read into the
    /// layers together, so a project with more than one page must not be sent as it is.
    /// </summary>
    public IReadOnlyList<string> PageNames { get; init; } = [];

    /// <summary>
    /// LightBurn's Optimization Settings, "Cut inner shapes first". True when the file does
    /// not say, which is LightBurn's default.
    /// </summary>
    public bool InnerShapesFirst { get; init; } = true;

    /// <summary>
    /// LightBurn's Optimization Settings, "Order by Layer". While it is on, inner shapes are only
    /// put first inside each layer. True when the file does not say, which is LightBurn's default.
    /// </summary>
    public bool OrderByLayer { get; init; } = true;

    public bool MirrorX { get; init; }
    public bool MirrorY { get; init; }

    /// <summary>The small PNG picture LightBurn saves in the file, or null if there is none.</summary>
    public byte[]? Thumbnail { get; init; }

    public List<LbrnLayer> Layers { get; } = [];

    /// <summary>Things the reader skipped or could not use, in plain words.</summary>
    public List<string> Notes { get; } = [];
}
