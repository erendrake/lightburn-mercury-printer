using MercuryLaser.Configuration;
using MercuryLaser.Geometry;
using MercuryLaser.Imaging;
using MercuryLaser.LightBurn;
using MercuryLaser.Tests.Golden;

namespace MercuryLaser.Tests.LightBurn;

/// <summary>
/// Compares our reading of a file with LightBurn's own drawing of it: the thumbnail LightBurn puts
/// in every file it saves. The other tests check the reader against our understanding of the format,
/// so they cannot notice when that is wrong; this one can. Any golden case saved by LightBurn is
/// checked by itself.
/// </summary>
public class LightBurnPictureTests
{
    /// <summary>How far, in thumbnail pixels, a line may be from where LightBurn drew it.</summary>
    private const double TolerancePixels = 2.5;

    /// <summary>LightBurn draws lines soft-edged and in the layer's color, yellow included. Anything darker than this is part of a line.</summary>
    private const int Dark = 240;

    public static TheoryData<string> CasesSavedByLightBurn()
    {
        TheoryData<string> data = [];
        foreach (string name in GoldenCase.AllNames())
        {
            string text = File.ReadAllText(GoldenCase.Named(name).DrawingPath);
            if (text.Contains("<Thumbnail Source=\"")) data.Add(name);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(CasesSavedByLightBurn))]
    public void Our_outlines_lie_on_LightBurns_own_picture(string caseName)
    {
        LbrnProject project = LbrnReader.Read(GoldenCase.Named(caseName).DrawingPath);
        GrayImage picture = PngDecoder.Decode(project.Thumbnail!);
        List<Point2> drawn = DarkPixels(picture);
        List<Point2> ours = OutlinePoints(project, drawn);

        // Both ways: everything we would cut is in the picture, and everything in the picture is ours.
        Assert.InRange(Farthest(ours, drawn), 0, TolerancePixels);
        Assert.InRange(Farthest(drawn, ours), 0, TolerancePixels);
    }

    [Fact]
    public void The_check_notices_a_curve_read_the_wrong_way()
    {
        // The misreading that let bezier-path through: a handle with no y taken as no handle,
        // so the curve bent as if the handle were on its own point.
        string drawing = File.ReadAllText(GoldenCase.Named("bezier-path").DrawingPath);
        LbrnProject wrong = LbrnReader.Parse(drawing.Replace("c1x1V", "c1x40c1y20V").Replace("c1x1<", "c1x40c1y45<"));
        List<Point2> drawn = DarkPixels(PngDecoder.Decode(wrong.Thumbnail!));

        Assert.True(Farthest(drawn, OutlinePoints(wrong, drawn)) > 10);
    }

    private static List<Point2> DarkPixels(GrayImage picture)
    {
        List<Point2> result = [];
        for (int y = 0; y < picture.Height; y++)
            for (int x = 0; x < picture.Width; x++)
                if (picture[x, y] < Dark) result.Add(new Point2(x, y));
        return result;
    }

    /// <summary>
    /// Points every half pixel along our outlines, turned the way LightBurn's screen shows them and
    /// scaled to fit the picture. One scale for both directions, so a stretched shape does not pass.
    /// </summary>
    private static List<Point2> OutlinePoints(LbrnProject project, List<Point2> drawn)
    {
        LaserSettings settings = new();
        Affine toScreen = LightBurnConverter.PageTransform(settings, LightBurnConverter.OriginOf(project));
        List<List<Point2>> paths = project.Layers.SelectMany(layer => layer.Paths)
            .Select(path => path.Points.Select(toScreen.Apply).ToList()).ToList();

        (Point2 low, Point2 high) = Extent(paths.SelectMany(path => path));
        (Point2 drawnLow, Point2 drawnHigh) = Extent(drawn);
        double scale = Math.Max(drawnHigh.X - drawnLow.X, drawnHigh.Y - drawnLow.Y) / Math.Max(high.X - low.X, high.Y - low.Y);
        Affine fit = Affine.ScaleThenMove(scale, scale,
            (drawnLow.X + drawnHigh.X) / 2 - scale * (low.X + high.X) / 2,
            (drawnLow.Y + drawnHigh.Y) / 2 - scale * (low.Y + high.Y) / 2);

        List<Point2> result = [];
        foreach (List<Point2> path in paths)
        {
            for (int i = 1; i < path.Count; i++)
            {
                Point2 a = fit.Apply(path[i - 1]), b = fit.Apply(path[i]);
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(Squared(a, b)) * 2));
                for (int k = 0; k <= steps; k++)
                    result.Add(new Point2(a.X + (b.X - a.X) * k / steps, a.Y + (b.Y - a.Y) * k / steps));
            }
        }
        return result;
    }

    private static (Point2 Low, Point2 High) Extent(IEnumerable<Point2> points)
    {
        List<Point2> all = points.ToList();
        return (new Point2(all.Min(p => p.X), all.Min(p => p.Y)), new Point2(all.Max(p => p.X), all.Max(p => p.Y)));
    }

    /// <summary>The largest distance from one of <paramref name="points"/> to the nearest of <paramref name="others"/>.</summary>
    private static double Farthest(List<Point2> points, List<Point2> others)
    {
        List<Point2> pixels = others.Select(p => new Point2(Math.Round(p.X), Math.Round(p.Y))).Distinct().ToList();
        return points.Select(p => new Point2(Math.Round(p.X), Math.Round(p.Y))).Distinct()
            .Max(p => Math.Sqrt(pixels.Min(other => Squared(p, other))));
    }

    private static double Squared(Point2 a, Point2 b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
}
