using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments;

/// <summary>
/// Stamp pictures, where set pixels stand and the rest is burned away. The window draws the
/// text with Windows' fonts and frames it here; the command line and the tests use
/// <see cref="Default"/>, a block letter T made of rectangles, so they need no fonts.
/// </summary>
public static class StampArtwork
{
    /// <summary>What to say when there is no text to frame.</summary>
    public const string EmptyTextMessage = "Type the text for the stamp.";

    /// <summary>The space between the text and the oval, and around the oval, in mm (experiment 25's default).</summary>
    public const double DefaultMarginMm = 3;

    /// <summary>The oval's width, in mm (experiment 25's default).</summary>
    public const double DefaultRingMm = 1.5;

    /// <summary>The height of a capital letter, in mm.</summary>
    public const double CapHeightMm = 8;

    // The block T: a bar across the top and a stem down the middle.
    private const double TWidthMm = 13;
    private const double TBarMm = 2;
    private const double TStemMm = 2.5;

    /// <summary>
    /// A block letter T, 13 mm wide and <see cref="CapHeightMm"/> tall, framed by <see cref="Frame"/>:
    /// about 33 x 26 mm with the default margin and ring.
    /// </summary>
    public static MonoBitmap Default(int dpi, double marginMm = DefaultMarginMm, double ringMm = DefaultRingMm)
    {
        int width = Px(TWidthMm, dpi), height = Px(CapHeightMm, dpi);
        int bar = Px(TBarMm, dpi), stem = Px(TStemMm, dpi);
        int stemLeft = (width - stem) / 2;
        MonoBitmap letter = new(width, height);
        for (int y = 0; y < height; y++)
        {
            if (y < bar) letter.SetRun(y, 0, width - 1);
            else letter.SetRun(y, stemLeft, stemLeft + stem - 1);
        }

        return Frame(letter, dpi, marginMm, ringMm);
    }

    /// <summary>
    /// Puts an oval ring around the standing pixels of <paramref name="text"/>. The text is centred;
    /// the oval's inside edge is the ellipse through the corners of the text's box (half the box
    /// times the square root of 2) grown by <paramref name="marginMm"/>; the outside edge is that
    /// ellipse with <paramref name="ringMm"/> added to both half-axes. So the ring is
    /// <paramref name="ringMm"/> wide only at its four ends and thinner on the diagonals: about
    /// 1.5 percent for the default T, about 9 percent for TEST, up to about 30 percent for the
    /// longest text that fits. Outside the ring is <paramref name="marginMm"/> of
    /// border, which is burned too. Refuses a picture with nothing standing.
    /// </summary>
    public static MonoBitmap Frame(MonoBitmap text, int dpi, double marginMm, double ringMm)
    {
        if (!TryBounds(text, out int textLeft, out int textTop, out int textRight, out int textBottom))
            throw new InvalidOperationException(EmptyTextMessage);

        double margin = Length.Pixels(marginMm, dpi), ring = Length.Pixels(ringMm, dpi);
        int textWidth = textRight - textLeft + 1, textHeight = textBottom - textTop + 1;
        double aInner = textWidth / 2.0 * Math.Sqrt(2) + margin, bInner = textHeight / 2.0 * Math.Sqrt(2) + margin;
        double aOuter = aInner + ring, bOuter = bInner + ring;

        int width = (int)Math.Ceiling(FramedLength(textWidth, margin, ring));
        int height = (int)Math.Ceiling(FramedLength(textHeight, margin, ring));
        double cx = width / 2.0, cy = height / 2.0;
        MonoBitmap framed = new(width, height);
        for (int y = 0; y < height; y++)
        {
            double dy = y + 0.5 - cy;
            for (int x = 0; x < width; x++)
            {
                double dx = x + 0.5 - cx;
                bool insideOuter = (dx / aOuter) * (dx / aOuter) + (dy / bOuter) * (dy / bOuter) <= 1;
                bool insideInner = (dx / aInner) * (dx / aInner) + (dy / bInner) * (dy / bInner) <= 1;
                if (insideOuter && !insideInner) framed.Set(x, y);
            }
        }

        // The text's box centred on the oval's centre.
        int offsetX = (width - textWidth) / 2 - textLeft, offsetY = (height - textHeight) / 2 - textTop;
        for (int y = textTop; y <= textBottom; y++)
        {
            for (int x = textLeft; x <= textRight; x++)
            {
                if (text[x, y]) framed.Set(x + offsetX, y + offsetY);
            }
        }

        return framed;
    }

    /// <summary>
    /// How wide (or tall) <see cref="Frame"/> makes the picture for text that wide (or tall), all in
    /// the same unit: the oval through the text box's corners, the margin, the ring, the margin again,
    /// on both sides. Lets the window refuse long text before drawing it.
    /// </summary>
    public static double FramedLength(double text, double margin, double ring) =>
        2 * (text / 2 * Math.Sqrt(2) + margin + ring + margin);

    /// <summary>Every pixel flipped: what stood is burned and the other way round. Bits past the right edge stay clear.</summary>
    public static MonoBitmap Inverted(MonoBitmap picture)
    {
        MonoBitmap inverted = new(picture.Width, picture.Height);
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                if (!picture[x, y]) inverted.Set(x, y);
            }
        }

        return inverted;
    }

    /// <summary>The picture flipped left to right, as a stamp must be to print the right way round.</summary>
    public static MonoBitmap Mirrored(MonoBitmap picture)
    {
        MonoBitmap mirrored = new(picture.Width, picture.Height);
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                if (picture[x, y]) mirrored.Set(picture.Width - 1 - x, y);
            }
        }

        return mirrored;
    }

    private static bool TryBounds(MonoBitmap picture, out int left, out int top, out int right, out int bottom)
    {
        left = picture.Width;
        top = picture.Height;
        right = -1;
        bottom = -1;
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                if (!picture[x, y]) continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = y;
            }
        }

        return right >= 0;
    }

    private static int Px(double mm, int dpi) => (int)Math.Round(Length.Pixels(mm, dpi), MidpointRounding.AwayFromZero);
}
