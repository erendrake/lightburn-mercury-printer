using MercuryLaser.Imaging;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Matches an Image layer's Image Mode (ditherMode in the file) to a way of making dots.
/// Seen in real files: "stucki" (LightBurn 2.2.02) and "dithered" (0.9.24). The other
/// names are LightBurn's menu names in lower case, which is how those two are stored;
/// a name that does not match is skipped with a note, never guessed.
/// </summary>
public static class LightBurnImageMode
{
    /// <summary>The mode used when the file does not say: see <see cref="Choose"/>.</summary>
    public const DitherMethod Unstated = DitherMethod.Jarvis;

    /// <summary>The Image Modes that are engraved, as LightBurn's menu names them.</summary>
    public const string SupportedList = "Threshold, Ordered, Atkinson, Dither, Stucki, Jarvis or Grayscale";

    /// <summary>True for Grayscale: no dots, darker pixels burn deeper (the laser's 3D mode).</summary>
    public static bool IsGrayscale(LbrnLayer layer) =>
        string.Equals(layer.ImageMode?.Trim(), "grayscale", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The dither for a layer's Image Mode (other than Grayscale), or null when it cannot be engraved (the reason
    /// is added to <paramref name="notes"/>).
    /// </summary>
    public static DitherMethod? Choose(LbrnLayer layer, List<string> notes)
    {
        if (layer.ImageMode is null)
        {
            // LightBurn only writes a setting that is not its default, and which mode that is has not been seen.
            notes.Add($"Layer {layer.Name} does not say which Image Mode it uses. It was engraved with Jarvis dots. " +
                      "If that is not what you want, choose the Image Mode for the layer in LightBurn and save again.");
            return Unstated;
        }

        switch (layer.ImageMode.Trim().ToLowerInvariant())
        {
            case "threshold": return DitherMethod.Threshold;
            case "ordered": return DitherMethod.Ordered;
            case "dithered": return DitherMethod.FloydSteinberg;
            case "jarvis": return DitherMethod.Jarvis;
            case "stucki": return DitherMethod.Stucki;
            case "atkinson": return DitherMethod.Atkinson;
            default:
                notes.Add($"Layer {layer.Name} uses the Image Mode \"{layer.ImageMode}\", which Laser Send cannot " +
                          $"engrave. The layer was skipped. Set its Image Mode in LightBurn to {SupportedList}, and save again.");
                return null;
        }
    }
}
