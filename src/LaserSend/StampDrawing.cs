using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;

namespace LaserSend;

/// <summary>
/// Draws the stamp's text with a Windows font into a black and white picture at the job's
/// resolution, then puts the oval round it (<see cref="StampArtwork.Frame"/>). The library has
/// no font code, so this is the only place text becomes pixels.
///
/// Sizing: the text is drawn as outlines (<see cref="GraphicsPath.AddString(string, FontFamily, int, float, PointF, StringFormat)"/>),
/// whose box is the letters' own ink, not the font's line spacing. A capital H is drawn first
/// to measure how tall a capital comes out at a trial size, and the size is scaled so it is
/// <see cref="StampArtwork.CapHeightMm"/>. Lower-case letters and descenders come out at
/// whatever size that font gives them.
/// </summary>
internal static class StampDrawing
{
    private const float TrialSize = 200f;

    // Read once: SystemFonts.DefaultFont hands out a new Font each time, and listing the fonts
    // on every rebuild is slow. A font installed while the window is open shows next time.
    private static readonly Lazy<string> DefaultName = new(() =>
    {
        using Font font = SystemFonts.DefaultFont;
        return font.FontFamily.Name;
    });

    private static readonly Lazy<IReadOnlyList<string>> Installed = new(() =>
        FontFamily.Families.Select(family => family.Name).ToList());

    /// <summary>The font used when the one asked for is not on this PC.</summary>
    public static string DefaultFontName => DefaultName.Value;

    /// <summary>The names of the fonts on this PC, read once.</summary>
    public static IReadOnlyList<string> FontNames => Installed.Value;

    /// <summary>True when a font of this name is on this PC.</summary>
    public static bool IsInstalled(string fontName) =>
        FontNames.Any(name => string.Equals(name, fontName, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The text in the named font (the default font when it is not on this PC), capitals
    /// <see cref="StampArtwork.CapHeightMm"/> tall, inside its oval. Set pixels stand.
    /// </summary>
    public static MonoBitmap Draw(string text, string fontName, int dpi, double marginMm, double ringMm)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException(StampArtwork.EmptyTextMessage);

        using FontFamily family = IsInstalled(fontName) ? new FontFamily(fontName) : new FontFamily(DefaultFontName);
        FontStyle style = UsableStyle(family);
        float capPx = (float)Length.Pixels(StampArtwork.CapHeightMm, dpi);

        // GenericTypographic hands out a new copy each time it is read: one per drawing, disposed.
        using StringFormat format = StringFormat.GenericTypographic;
        float capAtTrial;
        using (GraphicsPath capital = new())
        {
            capital.AddString("H", family, (int)style, TrialSize, PointF.Empty, format);
            capAtTrial = capital.GetBounds().Height;
        }

        if (!(capAtTrial > 0)) throw new InvalidOperationException("That font cannot draw letters. Pick another one.");

        using GraphicsPath path = new();
        path.AddString(text.Trim(), family, (int)style, TrialSize * capPx / capAtTrial, PointF.Empty, format);
        RectangleF bounds = path.GetBounds();
        if (!(bounds.Width > 0 && bounds.Height > 0)) throw new InvalidOperationException(StampArtwork.EmptyTextMessage);

        // Refuse text too long for a stamp before drawing it: very long text would need a huge canvas.
        // This checks the outline's box, worked through Frame's size sum; the job later checks the box
        // of the ink actually drawn. The two can differ by a pixel or two, so near the limit the size
        // shown here and the job's can differ by up to 1 mm. Both use the same check and message.
        double marginPx = Length.Pixels(marginMm, dpi), ringPx = Length.Pixels(ringMm, dpi);
        StampExperiment.CheckSize(
            Length.Millimetres(Math.Ceiling(StampArtwork.FramedLength(Math.Ceiling(bounds.Width), marginPx, ringPx)), dpi),
            Length.Millimetres(Math.Ceiling(StampArtwork.FramedLength(Math.Ceiling(bounds.Height), marginPx, ringPx)), dpi));

        // A pixel of room on each side so no edge of the ink is cut off.
        int width = (int)Math.Ceiling(bounds.Width) + 2, height = (int)Math.Ceiling(bounds.Height) + 2;
        MonoBitmap textPixels = new(width, height);
        using (Bitmap canvas = new(width, height, PixelFormat.Format32bppArgb))
        {
            using (Graphics graphics = Graphics.FromImage(canvas))
            {
                graphics.Clear(Color.White);
                graphics.SmoothingMode = SmoothingMode.None;           // hard edges: a pixel stands or it does not
                graphics.TranslateTransform(1 - bounds.X, 1 - bounds.Y);
                graphics.FillPath(Brushes.Black, path);
            }

            CopyDarkPixels(canvas, textPixels);
        }

        return StampArtwork.Frame(textPixels, dpi, marginMm, ringMm);
    }

    /// <summary>Regular if the font has it, else the first style it has.</summary>
    private static FontStyle UsableStyle(FontFamily family)
    {
        foreach (FontStyle style in new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic })
        {
            if (family.IsStyleAvailable(style)) return style;
        }

        return FontStyle.Regular;
    }

    /// <summary>Every pixel darker than mid gray in <paramref name="canvas"/> is set in <paramref name="target"/>.</summary>
    private static void CopyDarkPixels(Bitmap canvas, MonoBitmap target)
    {
        Rectangle all = new(0, 0, canvas.Width, canvas.Height);
        BitmapData data = canvas.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int[] row = new int[canvas.Width];
            for (int y = 0; y < canvas.Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, canvas.Width);
                for (int x = 0; x < canvas.Width; x++)
                {
                    Color color = Color.FromArgb(row[x]);
                    if (color.R + color.G + color.B < 3 * 128) target.Set(x, y);
                }
            }
        }
        finally
        {
            canvas.UnlockBits(data);
        }
    }
}
