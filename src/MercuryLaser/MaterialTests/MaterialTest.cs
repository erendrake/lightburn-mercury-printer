using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.MaterialTests;

/// <summary>
/// A material test ready to send: one job, or several to run one after the other on the same
/// piece when it needs more than the 16 settings a job can hold.
/// </summary>
/// <param name="Parts">The jobs, in the order they must run.</param>
/// <param name="LeftMm">Left edge of the whole test, from the home corner.</param>
/// <param name="TopMm">Back edge of the whole test, from the home corner.</param>
/// <param name="WidthMm">Width of the whole test, text and border included.</param>
/// <param name="DepthMm">Its size from front to back.</param>
/// <param name="Where">The size, and where to put the material, for the person.</param>
/// <param name="Notes">Things to know before burning it.</param>
public sealed record MaterialTest(
    IReadOnlyList<LaserJob> Parts, double LeftMm, double TopMm, double WidthMm, double DepthMm, string Where, IReadOnlyList<string> Notes)
{
    private const double CloseUpMarginMm = 3;
    private const double EdgeRoomMm = 0.1;

    private static readonly Rgb ThisPart = new(0, 0, 0);
    private static readonly Rgb OtherParts = new(178, 190, 205);

    /// <summary>
    /// A move cut short where it would take the test over the edge of the table. It stops a hair
    /// inside, so the center written down with two decimals still fits.
    /// </summary>
    public Point2 KeptOnTable(Point2 moveMm)
    {
        JobPicture table = Parts[0].Picture!;
        static double Kept(double move, double start, double size, double room) =>
            Math.Max(EdgeRoomMm - start, Math.Min(move, room - EdgeRoomMm - size - start));

        return new Point2(Kept(moveMm.X, LeftMm, WidthMm, table.TableWidthMm), Kept(moveMm.Y, TopMm, DepthMm, table.TableHeightMm));
    }

    /// <summary>The whole test on the table, with the work of one part in black and the rest in gray.</summary>
    public JobPicture Picture(int part)
    {
        IEnumerable<PictureShape> Shapes(int index, Rgb color) =>
            Parts[index].Picture!.Shapes.Select(shape => shape with { Color = color });

        JobPicture table = Parts[part].Picture!;
        return table with
        {
            Shapes = [.. Enumerable.Range(0, Parts.Count).Where(i => i != part).SelectMany(i => Shapes(i, OtherParts)), .. Shapes(part, ThisPart)],
        };
    }

    /// <summary>The same picture with only the test in it, so small squares can be seen.</summary>
    public JobPicture CloseUp(int part)
    {
        Point2 Moved(Point2 p) => new(p.X - LeftMm + CloseUpMarginMm, p.Y - TopMm + CloseUpMarginMm);
        return new JobPicture(WidthMm + 2 * CloseUpMarginMm, DepthMm + 2 * CloseUpMarginMm,
            Picture(part).Shapes.Select(shape => shape with
            {
                Outlines = shape.Outlines.Select(outline => (IReadOnlyList<Point2>)outline.Select(Moved).ToList()).ToList(),
            }).ToList());
    }
}
