using MercuryLaser.Imaging;

namespace MercuryLaser.Experiments;

/// <summary>
/// The built-in gray picture for experiment 28, made by arithmetic so a job is the same on every PC.
/// It has what tells dots and shades apart: a round ball with soft shading, a smooth strip from
/// white to black, and lines that get finer.
/// </summary>
public static class TestPicture
{
    /// <summary>Picture pixels per millimetre at the size it is engraved.</summary>
    public const int PixelsPerMm = 10;

    /// <summary>Width on the wood.</summary>
    public const int WidthMm = 60;

    /// <summary>Depth on the wood.</summary>
    public const int DepthMm = 40;

    private const int StripTop = 300;               // the strip is the front 10 mm
    private const int BallX = 150, BallY = 145, BallRadius = 125;
    private const int LinesLeft = 310, LinesRight = 580;

    /// <summary>Draws it: 0 is black (burned most), 255 is white (left alone).</summary>
    public static GrayImage Create()
    {
        GrayImage picture = new(WidthMm * PixelsPerMm, DepthMm * PixelsPerMm);
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++) picture[x, y] = (byte)Math.Round(255 * Lightness(x, y, picture.Width));
        }
        return picture;
    }

    /// <summary>0 black to 1 white.</summary>
    private static double Lightness(int x, int y, int width)
    {
        if (y >= StripTop) return 1 - (double)x / (width - 1);

        double dx = (x - BallX) / (double)BallRadius, dy = (y - BallY) / (double)BallRadius;
        double fromCenter = dx * dx + dy * dy;
        if (fromCenter <= 1)
        {
            // Lit from the back left, with a little light everywhere.
            double towardLight = (-dx - dy + 1.4 * Math.Sqrt(1 - fromCenter)) / Math.Sqrt(1 + 1 + 1.4 * 1.4);
            return 0.1 + 0.9 * Math.Max(0, towardLight);
        }

        // Five groups of lines from the back to the front: 2, 1, 0.5, 0.3 and 0.2 mm wide, with gaps the same.
        if (x is >= LinesLeft and < LinesRight && y is >= 20 and < 270)
        {
            int group = (y - 20) / 50;
            if ((y - 20) % 50 >= 40) return 1;
            int[] lineWidths = [20, 10, 5, 3, 2];
            return (x - LinesLeft) / lineWidths[group] % 2 == 0 ? 0 : 1;
        }

        return 1;
    }
}
