using System.Globalization;
using MercuryLaser.Configuration;
using MercuryLaser.Geometry;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>
/// Random curves, from the file to the decoded job: what the laser would cut must follow the exact
/// curve, worked out here by halving (de Casteljau) and not with the converter's own formula.
/// The seeds are fixed, so a failure comes back every time.
/// </summary>
public class CurveJobTests
{
    /// <summary>
    /// 0.03 mm for the longer pieces (D71), and what rounding to a pixel and chopping the curve can add.
    /// </summary>
    private const double ToleranceMm = 0.08;

    private const double MmPerPixel = 25.4 / 500;

    public static TheoryData<int> Seeds()
    {
        TheoryData<int> data = [];
        for (int seed = 1; seed <= 100; seed++) data.Add(seed);
        return data;
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_random_curve_is_cut_where_the_maths_says(int seed)
    {
        Random random = new(seed);
        double size = seed % 3 == 0 ? 2 : seed % 3 == 1 ? 25 : 120;         // tiny, ordinary, and large
        Point2[] c = [.. Enumerable.Range(0, 4).Select(_ => new Point2(Pick(random, size), Pick(random, size)))];
        double turn = random.NextDouble() * 2 * Math.PI, mirror = seed % 2 == 0 ? 1 : -1, stretch = 0.6 + random.NextDouble() * 0.6;
        Affine placed = new(Math.Cos(turn) * mirror, Math.Sin(turn) * mirror, -Math.Sin(turn) * stretch, Math.Cos(turn) * stretch, 300, 200);

        DecodedJob job = Decoded(
            $"V{N(c[0].X)} {N(c[0].Y)}{Handle("c0", c[1])}c1x1V{N(c[3].X)} {N(c[3].Y)}c0x1{Handle("c1", c[2])}",
            string.Join(' ', new[] { placed.M11, placed.M12, placed.M21, placed.M22, placed.Dx, placed.Dy }.Select(N)));

        List<(Point2 From, Point2 To)> cuts = [.. job.CutsFor(1).Select(cut => (ToMm(cut.From), ToMm(cut.To)))];
        List<(Point2 From, Point2 To)> exact = [];
        Point2 last = placed.Apply(c[0]);
        for (int i = 1; i <= 2000; i++)
        {
            Point2 next = placed.Apply(OnCurve(c, i / 2000.0));
            exact.Add((last, next));
            last = next;
        }

        Assert.All(exact, piece => Assert.InRange(ToNearest(piece.To, cuts), 0, ToleranceMm));
        foreach ((Point2 from, Point2 to) in cuts)
        {
            Point2 middle = Between(from, to, 0.5);
            Assert.InRange(ToNearest(middle, exact), 0, ToleranceMm);
            Assert.InRange(ToNearest(to, exact), 0, ToleranceMm);
        }
        // One stroke from one end to the other: nothing skipped or cut twice.
        for (int i = 1; i < cuts.Count; i++) Assert.Equal(cuts[i - 1].To, cuts[i].From);
    }

    private static DecodedJob Decoded(string vertices, string transform) =>
        JobDecoder.Decode(LightBurnConverter.Convert(new LaserSettings(), LbrnReader.Parse(
            LbrnXml.Project(LbrnXml.Layer(0), LbrnXml.Path(0, vertices, "B0 1", transform))), "Test").Bytes);

    /// <summary>A coordinate that is exactly 0 now and then, because LightBurn writes 0 differently.</summary>
    private static double Pick(Random random, double size) =>
        random.Next(6) == 0 ? 0 : Math.Round((random.NextDouble() - 0.5) * size, 4);

    /// <summary>The way LightBurn writes a handle: a number that is 0 is left out.</summary>
    private static string Handle(string name, Point2 at) =>
        (at.X == 0 ? "" : $"{name}x{N(at.X)}") + (at.Y == 0 ? "" : $"{name}y{N(at.Y)}");

    private static string N(double value) => value.ToString("0.########", CultureInfo.InvariantCulture);

    /// <summary>From machine pixels to LightBurn's millimetres, measured up from the front left corner.</summary>
    private static Point2 ToMm(PixelPoint p) =>
        new((p.X - JobDecoder.XOffsetAt500Dpi) * MmPerPixel, new LaserSettings().WorkspaceHeightMm - p.Y * MmPerPixel);

    private static Point2 OnCurve(Point2[] c, double t)
    {
        Point2 a = Between(c[0], c[1], t), b = Between(c[1], c[2], t), d = Between(c[2], c[3], t);
        return Between(Between(a, b, t), Between(b, d, t), t);
    }

    private static Point2 Between(Point2 a, Point2 b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static double ToNearest(Point2 p, List<(Point2 From, Point2 To)> pieces) => pieces.Min(piece =>
    {
        double dx = piece.To.X - piece.From.X, dy = piece.To.Y - piece.From.Y, square = dx * dx + dy * dy;
        double t = square == 0 ? 0 : Math.Clamp(((p.X - piece.From.X) * dx + (p.Y - piece.From.Y) * dy) / square, 0, 1);
        return Math.Sqrt(Math.Pow(p.X - piece.From.X - t * dx, 2) + Math.Pow(p.Y - piece.From.Y - t * dy, 2));
    });
}
