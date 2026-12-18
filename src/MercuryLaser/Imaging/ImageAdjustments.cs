namespace MercuryLaser.Imaging;

/// <summary>
/// The picture changes LightBurn's Adjust Image window keeps on each picture (the
/// Gamma, Brightness, Contrast and Enhance attributes of a Bitmap shape).
///
/// LightBurn does not publish its formulas, so <see cref="Apply"/> uses the usual ones:
/// gamma as value^(1/gamma), brightness as a shift of brightness/100 of full scale,
/// contrast as a stretch about middle gray by (100 + contrast)/100. Close, not exact.
/// Enhance (sharpening) is not done at all.
/// </summary>
/// <param name="Gamma">LightBurn's default is 1.</param>
/// <param name="Brightness">LightBurn's default is 0.</param>
/// <param name="Contrast">LightBurn's default is 0.</param>
/// <param name="EnhanceAmount">LightBurn's default is 0, which means off.</param>
public sealed record ImageAdjustments(double Gamma, double Brightness, double Contrast, double EnhanceAmount)
{
    public static readonly ImageAdjustments None = new(1, 0, 0, 0);

    /// <summary>True when gamma, brightness or contrast differ from LightBurn's defaults.</summary>
    public bool ChangesTones => Math.Abs(Gamma - 1) > 1e-6 || Brightness != 0 || Contrast != 0;

    public bool Enhances => EnhanceAmount != 0;

    /// <summary>A new picture with gamma, brightness and contrast applied. Enhance is left out.</summary>
    public GrayImage Apply(GrayImage image)
    {
        if (!ChangesTones) return image;

        byte[] table = new byte[256];
        double gamma = Gamma > 0 ? Gamma : 1;
        double stretch = Math.Max(0, (100 + Contrast) / 100);
        for (int i = 0; i < 256; i++)
        {
            double value = Math.Pow(i / 255.0, 1 / gamma);
            value += Brightness / 100;
            value = (value - 0.5) * stretch + 0.5;
            table[i] = (byte)Math.Clamp(Math.Round(value * 255), 0, 255);
        }

        byte[] pixels = new byte[image.Pixels.Length];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = table[image.Pixels[i]];
        return new GrayImage(image.Width, image.Height, pixels);
    }
}
