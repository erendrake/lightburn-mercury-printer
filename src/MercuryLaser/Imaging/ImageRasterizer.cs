using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Imaging;

/// <summary>
/// Turns a placed picture into burned and unburned pixels: resamples it to the job's
/// pixels, then dithers the shades of gray into dots.
/// </summary>
public static class ImageRasterizer
{
    /// <summary>Most samples per job pixel, each way, when the picture is finer than the job.</summary>
    public const int MaxSamplesPerSide = 4;

    /// <summary>Weights for spreading a pixel's error to the pixels after it: across, down, weight.</summary>
    private readonly record struct Spread(int Dx, int Dy, int Weight);

    private static readonly Spread[] FloydSteinberg = [new(1, 0, 7), new(-1, 1, 3), new(0, 1, 5), new(1, 1, 1)];

    private static readonly Spread[] Jarvis =
    [
        new(1, 0, 7), new(2, 0, 5),
        new(-2, 1, 3), new(-1, 1, 5), new(0, 1, 7), new(1, 1, 5), new(2, 1, 3),
        new(-2, 2, 1), new(-1, 2, 3), new(0, 2, 5), new(1, 2, 3), new(2, 2, 1),
    ];

    private static readonly Spread[] Stucki =
    [
        new(1, 0, 8), new(2, 0, 4),
        new(-2, 1, 2), new(-1, 1, 4), new(0, 1, 8), new(1, 1, 4), new(2, 1, 2),
        new(-2, 2, 1), new(-1, 2, 2), new(0, 2, 4), new(1, 2, 2), new(2, 2, 1),
    ];

    // Atkinson's six eighths add up to 6/8 on purpose: a quarter of the error is dropped.
    private static readonly Spread[] Atkinson =
        [new(1, 0, 1), new(2, 0, 1), new(-1, 1, 1), new(0, 1, 1), new(1, 1, 1), new(0, 2, 1)];

    private static readonly int[] Bayer8 =
    [
        0, 32, 8, 40, 2, 34, 10, 42, 48, 16, 56, 24, 50, 18, 58, 26,
        12, 44, 4, 36, 14, 46, 6, 38, 60, 28, 52, 20, 62, 30, 54, 22,
        3, 35, 11, 43, 1, 33, 9, 41, 51, 19, 59, 27, 49, 17, 57, 25,
        15, 47, 7, 39, 13, 45, 5, 37, 63, 31, 55, 23, 61, 29, 53, 21,
    ];

    /// <summary>
    /// Sets the bits of <paramref name="bitmap"/> that the picture burns. Pixels are only
    /// ever set, never cleared, so a picture can share a bitmap with filled shapes.
    /// </summary>
    /// <param name="left">Page X of the bitmap's first column.</param>
    /// <param name="top">Page Y of the bitmap's first row.</param>
    /// <param name="imageToPage">
    /// From picture coordinates (0, 0 at the top-left corner of the first stored pixel,
    /// one unit per pixel) to page pixels.
    /// </param>
    public static void Draw(MonoBitmap bitmap, int left, int top, GrayImage image, Affine imageToPage, DitherMethod method)
    {
        Affine pageToImage = imageToPage.Inverse();
        Point2[] corners =
        [
            imageToPage.Apply(0, 0), imageToPage.Apply(image.Width, 0),
            imageToPage.Apply(0, image.Height), imageToPage.Apply(image.Width, image.Height),
        ];
        int firstX = Math.Max(0, (int)Math.Floor(corners.Min(c => c.X)) - left);
        int lastX = Math.Min(bitmap.Width - 1, (int)Math.Ceiling(corners.Max(c => c.X)) - left);
        int firstY = Math.Max(0, (int)Math.Floor(corners.Min(c => c.Y)) - top);
        int lastY = Math.Min(bitmap.Height - 1, (int)Math.Ceiling(corners.Max(c => c.Y)) - top);
        if (firstX > lastX || firstY > lastY) return;

        int samples = SamplesFor(pageToImage);

        int width = lastX - firstX + 1;
        Spread[]? spread = SpreadFor(method);
        int divisor = method == DitherMethod.Atkinson ? 8 : spread?.Sum(s => s.Weight) ?? 1;
        const int Margin = 2;                                           // the widest spread reaches two pixels sideways
        float[][] errors = [new float[width + 2 * Margin], new float[width + 2 * Margin], new float[width + 2 * Margin]];
        float[] darkness = new float[width];
        bool[] inside = new bool[width];

        for (int row = firstY; row <= lastY; row++)
        {
            SampleRow(image, pageToImage, left + firstX, top + row, samples, darkness, inside);
            bool backwards = spread is not null && (row - firstY) % 2 == 1;   // serpentine: every other row right to left

            for (int step = 0; step < width; step++)
            {
                int i = backwards ? width - 1 - step : step;
                if (!inside[i]) continue;
                int pageX = left + firstX + i, pageY = top + row;

                bool burn;
                if (spread is null)
                {
                    double threshold = method == DitherMethod.Ordered
                        ? (Bayer8[(pageY & 7) * 8 + (pageX & 7)] + 0.5) * 255 / 64
                        : 127.5;
                    burn = darkness[i] > threshold;
                }
                else
                {
                    float wanted = darkness[i] + errors[0][i + Margin];
                    burn = wanted > 127.5f;
                    float error = wanted - (burn ? 255 : 0);
                    foreach (Spread s in spread)
                    {
                        int target = i + (backwards ? -s.Dx : s.Dx);
                        if (target < 0 || target >= width) continue;
                        errors[s.Dy][target + Margin] += error * s.Weight / divisor;
                    }
                }
                if (burn) bitmap.Set(firstX + i, row);
            }

            // Move the error rows up one: the next row's errors become this row's.
            float[] done = errors[0];
            errors[0] = errors[1];
            errors[1] = errors[2];
            Array.Clear(done);
            errors[2] = done;
        }
    }

    /// <summary>
    /// Draws the picture with a burn level per pixel: black at the pen's full power, white at
    /// <paramref name="whiteLevel"/>, evenly in between. With white at 0 this is exactly what
    /// the old driver's 3D mode does (checked against captured jobs).
    /// </summary>
    /// <param name="whiteLevel">The level for white, 0 to <see cref="MercuryMachine.DeepestLevel"/>. Not burned outside the picture.</param>
    /// <param name="penPower">The pen's power in percent, which scales every level.</param>
    public static void DrawDepth(GrayBitmap bitmap, int left, int top, GrayImage image, Affine imageToPage, byte whiteLevel,
                                 int penPower)
    {
        Affine pageToImage = imageToPage.Inverse();
        int samples = SamplesFor(pageToImage);
        float[] darkness = new float[bitmap.Width];
        bool[] inside = new bool[bitmap.Width];
        for (int y = 0; y < bitmap.Height; y++)
        {
            SampleRow(image, pageToImage, left, top + y, samples, darkness, inside);
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (!inside[x]) continue;
                double level = whiteLevel + darkness[x] * (MercuryMachine.DeepestLevel - whiteLevel) / 255.0;
                bitmap.Deepen(x, y, MercuryMachine.DepthByte((int)Math.Round(level, MidpointRounding.AwayFromZero), penPower));
            }
        }
    }

    /// <summary>How finely to sample each way: about once per picture pixel that a job pixel spans.</summary>
    private static int SamplesFor(Affine pageToImage)
    {
        double span = Math.Max(Math.Sqrt(pageToImage.M11 * pageToImage.M11 + pageToImage.M12 * pageToImage.M12),
                               Math.Sqrt(pageToImage.M21 * pageToImage.M21 + pageToImage.M22 * pageToImage.M22));
        return Math.Clamp((int)Math.Ceiling(span - 1e-9), 1, MaxSamplesPerSide);
    }

    private static Spread[]? SpreadFor(DitherMethod method) => method switch
    {
        DitherMethod.FloydSteinberg => FloydSteinberg,
        DitherMethod.Jarvis => Jarvis,
        DitherMethod.Stucki => Stucki,
        DitherMethod.Atkinson => Atkinson,
        _ => null,
    };

    /// <summary>
    /// Fills one row of darkness (0 none to 255 full burn) for the job pixels starting at
    /// page (<paramref name="pageX"/>, <paramref name="pageY"/>). A pixel is inside when any
    /// of its samples lands on the picture; samples off the picture count as white.
    /// </summary>
    private static void SampleRow(GrayImage image, Affine pageToImage, int pageX, int pageY, int samples,
                                  float[] darkness, bool[] inside)
    {
        for (int i = 0; i < darkness.Length; i++)
        {
            double total = 0;
            bool any = false;
            for (int sy = 0; sy < samples; sy++)
            {
                for (int sx = 0; sx < samples; sx++)
                {
                    Point2 at = pageToImage.Apply(pageX + i + (sx + 0.5) / samples, pageY + (sy + 0.5) / samples);
                    if (at.X < 0 || at.Y < 0 || at.X >= image.Width || at.Y >= image.Height) continue;
                    any = true;
                    total += 255 - Bilinear(image, at.X - 0.5, at.Y - 0.5);
                }
            }
            inside[i] = any;
            darkness[i] = (float)(total / (samples * samples));
        }
    }

    /// <summary>The gray at a point between pixel centers, blended from the four nearest pixels.</summary>
    private static double Bilinear(GrayImage image, double x, double y)
    {
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        double fx = x - x0, fy = y - y0;
        int xa = Math.Clamp(x0, 0, image.Width - 1), xb = Math.Clamp(x0 + 1, 0, image.Width - 1);
        int ya = Math.Clamp(y0, 0, image.Height - 1), yb = Math.Clamp(y0 + 1, 0, image.Height - 1);
        double topEdge = image[xa, ya] * (1 - fx) + image[xb, ya] * fx;
        double bottomEdge = image[xa, yb] * (1 - fx) + image[xb, yb] * fx;
        return topEdge * (1 - fy) + bottomEdge * fy;
    }
}
