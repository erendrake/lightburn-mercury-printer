using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Xps;

/// <summary>
/// Turns an XPS printout into a job. A shape's color picks the nearest pen from the
/// "pens" list in the settings file. Outlines are cut and filled shapes are engraved,
/// if that pen allows it. White is ignored.
/// </summary>
public static class XpsConverter
{
    public static LaserJob Convert(LaserSettings settings, XpsPage page)
    {
        if (settings.Pens.Count == 0) throw new InvalidOperationException("The pens list is empty.");
        List<Rgb> colors = settings.Pens
            .Select(p => Rgb.Parse(p.Color)
                         ?? throw new InvalidOperationException($"Pen \"{p.Name}\" has a transparent color."))
            .ToList();
        int NearestPen(Rgb color) => Enumerable.Range(0, colors.Count).MinBy(i => colors[i].DistanceTo(color));

        double scale = settings.Dpi / XpsPage.UnitsPerInch;
        List<Point2> ToPixels(Subpath subpath) =>
            subpath.Points.Select(p => new Point2(p.X * scale, p.Y * scale)).ToList();

        List<PenWork> pens = settings.Pens.Select((spec, i) => new PenWork
        {
            Name = spec.Name, Detail = colors[i].ToString(), Power = spec.Power, Speed = spec.Speed, Color = colors[i],
        }).ToList();

        Dictionary<string, int> skipped = [];
        void Skip(string why) => skipped[why] = skipped.GetValueOrDefault(why) + 1;

        foreach (XpsShape shape in page.Shapes)
        {
            if (shape.Fill is Rgb fill && !fill.IsWhite)
            {
                int pen = NearestPen(fill);
                if (settings.Pens[pen].Engrave)
                    pens[pen].Fills.Add(new FillRegion(shape.Subpaths.Select(ToPixels).ToList(), shape.EvenOdd));
                else
                    Skip($"filled shape(s) in {fill}: pen \"{settings.Pens[pen].Name}\" has engrave turned off");
            }
            if (shape.Stroke is Rgb stroke && !stroke.IsWhite)
            {
                int pen = NearestPen(stroke);
                if (settings.Pens[pen].Cut)
                {
                    foreach (Subpath subpath in shape.Subpaths)
                    {
                        List<Point2> points = ToPixels(subpath);
                        if (subpath.Closed && points[0] != points[^1]) points.Add(points[0]);
                        pens[pen].Cuts.Add(points);
                    }
                }
                else
                {
                    Skip($"outline(s) in {stroke}: pen \"{settings.Pens[pen].Name}\" has cut turned off");
                }
            }
        }

        List<string> notes = skipped.Select(kv => $"Skipped {kv.Value} {kv.Key}.").Concat(page.Warnings).ToList();
        return JobBuilder.Build(settings, "Laser", pens, notes, allowMove: true);
    }
}
