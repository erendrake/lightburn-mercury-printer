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

    public bool MirrorX { get; init; }
    public bool MirrorY { get; init; }

    /// <summary>The small PNG picture LightBurn saves in the file, or null if there is none.</summary>
    public byte[]? Thumbnail { get; init; }

    public List<LbrnLayer> Layers { get; } = [];

    /// <summary>Things the reader skipped or could not use, in plain words.</summary>
    public List<string> Notes { get; } = [];
}
