// Turns a drawing into a Mercury job. Two kinds of input:
//
//   LightBurn project (.lbrn2)   Each LightBurn layer becomes a laser pen, using the layer's
//                                own power, speed, pass count and order. Line layers are cut,
//                                Fill layers are engraved.
//
//   XPS printout (.oxps / .xps)  A shape's color picks a pen from the "pens" list in the
//                                settings file. Outlines are cut, filled shapes are engraved.
//
// Either way, all engraving is done first, then all cuts.

using System.Text;

namespace MercuryTest;

/// <summary>Everything one laser pen has to do, in page pixels (top-left origin).</summary>
public sealed class PenWork
{
    public string Name { get; init; } = "";
    public string Detail { get; init; } = "";       // shown in the report: color or layer mode
    public double Power { get; init; }
    public double Speed { get; init; }
    public int Passes { get; init; } = 1;
    public List<(List<List<(double X, double Y)>> Rings, bool EvenOdd)> Fills { get; } = [];
    public List<List<(double X, double Y)>> Cuts { get; } = [];
    public bool HasWork => Fills.Count > 0 || Cuts.Count > 0;
}

public static class Converter
{
    /// <summary>Converts a file, choosing the reader by its extension.</summary>
    public static (byte[] Job, string Report) ConvertFile(Settings s, string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".lbrn2" or ".lbrn" => Convert(s, LbrnReader.Read(path), Path.GetFileNameWithoutExtension(path)),
            ".oxps" or ".xps" => Convert(s, XpsReader.Read(path)),
            _ => throw new NotSupportedException(
                $"Don't know how to read \"{extension}\" files. Use a LightBurn .lbrn2 file or an XPS printout."),
        };
    }

    // ---------------------------------------------------------------- LightBurn

    public static (byte[] Job, string Report) Convert(Settings s, LbrnProject project, string name = "LightBurn")
    {
        double scale = s.Dpi / 25.4;                                    // mm to pixels
        double tableW = s.WorkspaceWidthMm, tableH = s.WorkspaceHeightMm;
        string origin = s.LightBurnOrigin.Replace("-", "").Replace(" ", "").ToLowerInvariant();
        if (origin is not ("bottomleft" or "topleft" or "bottomright" or "topright"))
            throw new InvalidOperationException(
                "lightBurnOrigin must be bottomLeft, topLeft, bottomRight or topRight.");

        // LightBurn measures from its origin corner. The laser measures from the top-left.
        (double X, double Y) ToPx((double X, double Y) p) => (
            (origin.EndsWith("right") ? tableW - p.X : p.X) * scale,
            (origin.StartsWith("bottom") ? tableH - p.Y : p.Y) * scale);

        var notes = new List<string>(project.Notes);
        var pens = new List<PenWork>();

        foreach (var layer in project.Layers.OrderBy(l => l.Priority).ThenBy(l => l.Index))
        {
            if (layer.Paths.Count == 0 || layer.Mode == "Tool") continue;
            if (!layer.Output) { notes.Add($"Layer {layer.Name} has output switched off. Skipped."); continue; }
            if (layer.Mode == "Image") { notes.Add($"Layer {layer.Name} is an Image layer. Skipped."); continue; }

            double speed = Math.Clamp(layer.Speed, 0.1, 100);
            if (layer.Speed > 100)
                notes.Add($"Layer {layer.Name} speed {layer.Speed:0.#} is above 100. Used 100.");

            var pen = new PenWork
            {
                Name = layer.Name,
                Detail = layer.Mode switch { "Cut" => "Line", "Scan" => "Fill", "Offset" => "Fill*", _ => layer.Mode },
                Power = Math.Clamp(layer.Power, 0, 100),
                Speed = speed,
                Passes = layer.Passes,
            };

            if (layer.Mode == "Cut")
            {
                foreach (var path in layer.Paths) pen.Cuts.Add(path.Points.Select(ToPx).ToList());
            }
            else if (layer.Mode is "Scan" or "Offset")
            {
                // LightBurn fills a layer as one picture: a shape inside another makes a hole.
                var rings = layer.Paths.Where(p => p.Closed).Select(p => p.Points.Select(ToPx).ToList()).ToList();
                int open = layer.Paths.Count(p => !p.Closed);
                if (open > 0) notes.Add($"Layer {layer.Name}: {open} open shape(s) can't be filled. Skipped.");
                if (layer.Mode == "Offset")
                    notes.Add($"Layer {layer.Name} is Offset Fill. It is engraved as a normal Fill.");
                if (rings.Count > 0) pen.Fills.Add((rings, true));
            }
            else
            {
                notes.Add($"Layer {layer.Name} has an unknown mode \"{layer.Mode}\". Skipped.");
            }
            if (pen.HasWork) pens.Add(pen);
        }

        if (project.MirrorX || project.MirrorY)
            notes.Add("This file was saved with a mirrored device origin. Check the position before cutting.");
        notes.Add($"Read as: LightBurn {project.AppVersion} file, origin {s.LightBurnOrigin}, " +
                  $"workspace {tableW:0.#} x {tableH:0.#} mm, speed number used as percent.");

        return Build(s, name, pens, notes, allowMove: false);
    }

    // ---------------------------------------------------------------- XPS printout

    public static (byte[] Job, string Report) Convert(Settings s, XpsPage page)
    {
        if (s.Pens.Count == 0) throw new InvalidOperationException("The pens list is empty.");
        var colors = s.Pens.Select(p => Rgb.Parse(p.Color)
            ?? throw new InvalidOperationException($"Pen \"{p.Name}\" has a transparent color.")).ToList();
        int PenFor(Rgb color) => Enumerable.Range(0, colors.Count).MinBy(i => colors[i].DistanceTo(color));

        double scale = s.Dpi / XpsPage.UnitsPerInch;
        (double X, double Y) ToPx((double X, double Y) p) => (p.X * scale, p.Y * scale);

        var pens = s.Pens.Select((p, i) => new PenWork
        {
            Name = p.Name, Detail = colors[i].ToString(), Power = p.Power, Speed = p.Speed,
        }).ToList();
        var skipped = new Dictionary<string, int>();
        void Skip(string why) => skipped[why] = skipped.GetValueOrDefault(why) + 1;

        foreach (var shape in page.Shapes)
        {
            if (shape.Fill is Rgb fill && !fill.IsWhite)
            {
                int pen = PenFor(fill);
                if (s.Pens[pen].Engrave)
                    pens[pen].Fills.Add((shape.Subpaths.Select(sp => sp.Points.Select(ToPx).ToList()).ToList(),
                                         shape.EvenOdd));
                else Skip($"filled shape(s) in {fill}: pen \"{s.Pens[pen].Name}\" has engrave turned off");
            }
            if (shape.Stroke is Rgb stroke && !stroke.IsWhite)
            {
                int pen = PenFor(stroke);
                if (s.Pens[pen].Cut)
                    foreach (var sub in shape.Subpaths)
                    {
                        var points = sub.Points.Select(ToPx).ToList();
                        if (sub.Closed && points[0] != points[^1]) points.Add(points[0]);
                        pens[pen].Cuts.Add(points);
                    }
                else Skip($"outline(s) in {stroke}: pen \"{s.Pens[pen].Name}\" has cut turned off");
            }
        }

        var notes = skipped.Select(kv => $"Skipped {kv.Value} {kv.Key}.").Concat(page.Warnings).ToList();
        return Build(s, "Laser", pens, notes, allowMove: true);
    }

    // ---------------------------------------------------------------- shared

    static (byte[] Job, string Report) Build(Settings s, string name, List<PenWork> pens,
                                             List<string> notes, bool allowMove)
    {
        if (pens.All(p => !p.HasWork))
            throw new InvalidOperationException("Nothing to do: the drawing has nothing to cut or engrave.");
        if (pens.Count > Mercury.Pens)
            throw new InvalidOperationException(
                $"The drawing uses {pens.Count} different settings. The laser can hold {Mercury.Pens} in one job.");
        foreach (var p in pens)
            if (p.Power is < 0 or > 100 || p.Speed is < 0.1 or > 100)
                throw new InvalidOperationException($"\"{p.Name}\": power must be 0 to 100 and speed 0.1 to 100.");

        var all = pens.SelectMany(p => p.Fills.SelectMany(f => f.Rings).Concat(p.Cuts)).SelectMany(r => r).ToList();
        double minX = all.Min(p => p.X), minY = all.Min(p => p.Y), maxX = all.Max(p => p.X), maxY = all.Max(p => p.Y);

        double shiftX = 0, shiftY = 0;
        if (allowMove && s.MoveTopLeftToXmm is double mx && s.MoveTopLeftToYmm is double my)
        {
            shiftX = mx * s.Dpi / 25.4 - minX;
            shiftY = my * s.Dpi / 25.4 - minY;
        }
        (double X, double Y) Place((double X, double Y) p) => (p.X + shiftX, p.Y + shiftY);

        double mm = 25.4 / s.Dpi;
        double leftMm = (minX + shiftX) * mm, topMm = (minY + shiftY) * mm;
        double rightMm = (maxX + shiftX) * mm, bottomMm = (maxY + shiftY) * mm;
        if (leftMm < -0.01 || topMm < -0.01 || rightMm > Mercury.TableXmm + 0.01 || bottomMm > Mercury.TableYmm + 0.01)
            throw new InvalidOperationException(
                $"The drawing spans {leftMm:0.#} to {rightMm:0.#} mm across and {topMm:0.#} to {bottomMm:0.#} mm down, " +
                $"which is off the {Mercury.TableXmm} x {Mercury.TableYmm} mm table.");

        var penTable = pens.Select(p => (Vs: Math.Clamp((int)Math.Round(p.Speed * 10), 1, 1000),
                                         Fs: (int)Math.Round(p.Power))).ToList();
        var job = new JobWriter(s.Dpi, name, penTable);
        var work = pens.Select(_ => new List<string>()).ToList();

        // Engraving first.
        for (int i = 0; i < pens.Count; i++)
        {
            if (pens[i].Fills.Count == 0) continue;
            var placed = pens[i].Fills.Select(f => (Rings: f.Rings.Select(r => r.Select(Place).ToList()).ToList(),
                                                    f.EvenOdd)).ToList();
            var points = placed.SelectMany(f => f.Rings).SelectMany(r => r).ToList();
            int left = Math.Max(0, (int)Math.Floor(points.Min(p => p.X)));
            int top = Math.Max(0, (int)Math.Floor(points.Min(p => p.Y)));
            int width = (int)Math.Ceiling(points.Max(p => p.X)) - left + 1;
            int height = (int)Math.Ceiling(points.Max(p => p.Y)) - top + 1;
            int stride = (width + 7) / 8;
            var bits = new byte[stride * height];
            foreach (var (rings, evenOdd) in placed)
                FillPolygon(bits, stride, left, top, width, height, rings, evenOdd);

            for (int pass = 0; pass < pens[i].Passes; pass++)
                job.EngraveBitmap(i + 1, penTable[i].Vs, left, top, width, height, bits);
            work[i].Add($"engrave {width * mm:0.#} x {height * mm:0.#} mm");
        }

        // Then cuts.
        for (int i = 0; i < pens.Count; i++)
        {
            if (pens[i].Cuts.Count == 0) continue;
            for (int pass = 0; pass < pens[i].Passes; pass++)
                foreach (var path in pens[i].Cuts)
                    job.CutPath(i + 1, Tidy(path.Select(Place)
                        .Select(p => (Math.Max(0, (int)Math.Round(p.X)), Math.Max(0, (int)Math.Round(p.Y))))));
            work[i].Add($"cut {pens[i].Cuts.Count} path(s)");
        }

        var report = new StringBuilder();
        report.AppendLine("Pen  Name        Kind     Power  Speed  Passes  Work");
        for (int i = 0; i < pens.Count; i++)
            report.AppendLine($"{i + 1,3}  {pens[i].Name,-10}  {pens[i].Detail,-7}  {pens[i].Power,5:0.#}  " +
                              $"{pens[i].Speed,5:0.#}  {pens[i].Passes,6}  " +
                              (work[i].Count > 0 ? string.Join(", ", work[i]) : "not used"));
        report.AppendLine();
        report.AppendLine($"Drawing: {rightMm - leftMm:0.#} x {bottomMm - topMm:0.#} mm, " +
                          $"top-left corner at {leftMm:0.#}, {topMm:0.#} mm from the laser's home corner. {s.Dpi} DPI.");
        foreach (string note in notes) report.AppendLine($"Note: {note}");

        int? park = s.ParkTopRight
            ? (int)Math.Round(Math.Min(rightMm + 10, Mercury.TableXmm) * s.Dpi / 25.4)
            : null;
        return (job.Finish(park), report.ToString());
    }

    /// <summary>Drops repeated points and merges runs of short segments that lie on one straight line.</summary>
    static List<(int X, int Y)> Tidy(IEnumerable<(int X, int Y)> points)
    {
        var result = new List<(int X, int Y)>();
        foreach (var p in points)
        {
            if (result.Count > 0 && result[^1] == p) continue;
            if (result.Count >= 2)
            {
                var a = result[^2];
                var b = result[^1];
                long cross = (long)(b.X - a.X) * (p.Y - b.Y) - (long)(b.Y - a.Y) * (p.X - b.X);
                long dot = (long)(b.X - a.X) * (p.X - b.X) + (long)(b.Y - a.Y) * (p.Y - b.Y);
                if (cross == 0 && dot > 0) { result[^1] = p; continue; }
            }
            result.Add(p);
        }
        return result;
    }

    /// <summary>Scanline fill: sets the bit for every pixel whose center is inside the shape.</summary>
    static void FillPolygon(byte[] bits, int stride, int left, int top, int width, int height,
                            List<List<(double X, double Y)>> rings, bool evenOdd)
    {
        var edges = new List<(double X1, double Y1, double X2, double Y2)>();
        foreach (var ring in rings)
            for (int i = 0; i < ring.Count; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % ring.Count];          // filled shapes are closed, whether or not they say so
                if (a.Y != b.Y) edges.Add((a.X, a.Y, b.X, b.Y));
            }
        if (edges.Count == 0) return;

        int firstRow = Math.Max(0, (int)Math.Floor(edges.Min(e => Math.Min(e.Y1, e.Y2)) - top));
        int lastRow = Math.Min(height - 1, (int)Math.Ceiling(edges.Max(e => Math.Max(e.Y1, e.Y2)) - top));
        var crossings = new List<(double X, int Direction)>();

        for (int row = firstRow; row <= lastRow; row++)
        {
            double y = top + row + 0.5;
            crossings.Clear();
            foreach (var e in edges)
                if ((e.Y1 <= y) != (e.Y2 <= y))
                    crossings.Add((e.X1 + (y - e.Y1) * (e.X2 - e.X1) / (e.Y2 - e.Y1), e.Y2 > e.Y1 ? 1 : -1));
            if (crossings.Count < 2) continue;
            crossings.Sort((p, q) => p.X.CompareTo(q.X));

            int winding = 0;
            for (int k = 0; k + 1 < crossings.Count; k++)
            {
                winding += crossings[k].Direction;
                bool inside = evenOdd ? k % 2 == 0 : winding != 0;
                if (!inside) continue;
                int from = Math.Max(0, (int)Math.Ceiling(crossings[k].X - 0.5) - left);
                int to = Math.Min(width - 1, (int)Math.Ceiling(crossings[k + 1].X - 0.5) - 1 - left);
                for (int x = from; x <= to; x++)
                    bits[row * stride + x / 8] |= (byte)(0x80 >> (x % 8));
            }
        }
    }
}
