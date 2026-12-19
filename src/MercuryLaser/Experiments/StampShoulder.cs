using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments;

/// <summary>
/// Turns a stamp's standing picture into 3D mode levels with a sloped shoulder, so the letters
/// are wide at the foot and strong enough to print. Each background pixel gets a step from the
/// driver's 16 (<see cref="MercuryMachine.ShoulderTable"/>) by its distance to the nearest
/// standing pixel: rising evenly from 0 to 15 across the shoulder, 15 beyond it. How deep the
/// laser burns at a level is not known, so the depth only sets the shoulder's width, not the
/// power. The levels are the driver's, from its code; none of it has run on the laser.
/// </summary>
public static class StampShoulder
{
    /// <summary>The shoulder angles the window offers, in degrees from the flat.</summary>
    public static IReadOnlyList<double> AngleChoices { get; } = [30, 45, 60];

    /// <summary>The depths the window offers, in mm.</summary>
    public static IReadOnlyList<double> DepthChoices { get; } = [0.5, 1, 1.5, 2];

    public const double DefaultAngleDegrees = 45;
    public const double DefaultDepthMm = 1;

    private const int TopStep = 15;

    // Chamfer distances: 3 for a step across, 4 for a step on the diagonal (close to 3 x the square root of 2).
    private const int Straight = 3;
    private const int Diagonal = 4;

    /// <summary>
    /// The shoulder's width in pixels: depth / tan(angle), in pixels at the job's resolution,
    /// rounded, and at least 1. 45 degrees and 1 mm at 500 dots per inch is 20.
    /// </summary>
    public static int WidthPx(double angleDegrees, double depthMm, int dpi)
    {
        if (!(angleDegrees > 0 && angleDegrees < 90)) throw new ArgumentOutOfRangeException(nameof(angleDegrees), "The angle must be between 0 and 90 degrees.");
        if (!(depthMm > 0)) throw new ArgumentOutOfRangeException(nameof(depthMm), "The depth must be above 0.");
        double widthMm = depthMm / Math.Tan(angleDegrees * Math.PI / 180);
        return Math.Max(1, (int)Math.Round(Length.Pixels(widthMm, dpi), MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// The level of every pixel of <paramref name="standing"/> (set pixels stand): 0 where it stands,
    /// rising across the shoulder, the darkest level for <paramref name="penPower"/> beyond it.
    /// </summary>
    public static GrayBitmap Burn(MonoBitmap standing, double angleDegrees, double depthMm, int dpi, int penPower)
    {
        int width = WidthPx(angleDegrees, depthMm, dpi);
        int[] distance = ChamferDistances(standing);
        byte[] levels = Enumerable.Range(0, TopStep + 1).Select(step => MercuryMachine.GrayLevel(step, penPower)).ToArray();

        GrayBitmap burn = new(standing.Width, standing.Height);
        for (int y = 0; y < standing.Height; y++)
        {
            for (int x = 0; x < standing.Width; x++)
            {
                double pixels = distance[y * standing.Width + x] / (double)Straight;
                int step = pixels >= width
                    ? TopStep
                    : (int)Math.Round(TopStep * pixels / width, MidpointRounding.AwayFromZero);
                burn[x, y] = levels[step];
            }
        }

        return burn;
    }

    /// <summary>
    /// Each pixel's distance to the nearest standing pixel, times 3, by the two-pass 3-4 chamfer
    /// method: within about 6 percent of the true distance. Standing pixels are 0. With nothing
    /// standing every distance is <see cref="int.MaxValue"/> / 2, which is past any shoulder.
    /// </summary>
    private static int[] ChamferDistances(MonoBitmap standing)
    {
        int w = standing.Width, h = standing.Height;
        const int Far = int.MaxValue / 2;
        int[] d = new int[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++) d[y * w + x] = standing[x, y] ? 0 : Far;
        }

        // Top left to bottom right, looking at the neighbors already passed.
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (d[i] == 0) continue;
                int best = d[i];
                if (x > 0) best = Math.Min(best, d[i - 1] + Straight);
                if (y > 0)
                {
                    best = Math.Min(best, d[i - w] + Straight);
                    if (x > 0) best = Math.Min(best, d[i - w - 1] + Diagonal);
                    if (x < w - 1) best = Math.Min(best, d[i - w + 1] + Diagonal);
                }
                d[i] = best;
            }
        }

        // Bottom right to top left, the other half of the neighbors.
        for (int y = h - 1; y >= 0; y--)
        {
            for (int x = w - 1; x >= 0; x--)
            {
                int i = y * w + x;
                if (d[i] == 0) continue;
                int best = d[i];
                if (x < w - 1) best = Math.Min(best, d[i + 1] + Straight);
                if (y < h - 1)
                {
                    best = Math.Min(best, d[i + w] + Straight);
                    if (x < w - 1) best = Math.Min(best, d[i + w + 1] + Diagonal);
                    if (x > 0) best = Math.Min(best, d[i + w - 1] + Diagonal);
                }
                d[i] = best;
            }
        }

        return d;
    }
}
