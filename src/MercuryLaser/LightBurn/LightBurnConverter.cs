using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Turns a LightBurn project into a job. Each LightBurn layer becomes a laser pen,
/// using the layer's own power, speed, pass count and order. Line layers are cut,
/// Fill layers are engraved. Why each rule is what it is: docs/decisions.md.
/// </summary>
public static class LightBurnConverter
{
    /// <summary>What LightBurn writes as the device name when no device is set up.</summary>
    public const string NoDeviceName = "No Machine";

    public static LaserJob Convert(LaserSettings settings, LbrnProject project, string name = "LightBurn")
    {
        LightBurnOrigin origin = ParseOrigin(settings.LightBurnOrigin);
        List<string> notes = [.. project.Notes];
        List<PenWork> pens = [];

        foreach (LbrnLayer layer in project.Layers.OrderBy(l => l.Priority).ThenBy(l => l.Index))
        {
            if (layer.Paths.Count == 0 || layer.Mode == "Tool") continue;
            if (!layer.Output)
            {
                notes.Add($"Layer {layer.Name} has output switched off. Skipped.");
                continue;
            }
            if (layer.Mode == "Image")
            {
                notes.Add($"Layer {layer.Name} is an Image layer. Skipped.");
                continue;
            }

            PenWork pen = PenFor(layer, settings, origin, notes);
            if (pen.HasWork) pens.Add(pen);
        }

        if (project.DeviceName.Equals(NoDeviceName, StringComparison.OrdinalIgnoreCase))
        {
            notes.Add("This file was saved with no machine chosen in LightBurn. Its place on the table may be wrong. " +
                      "Choose the laser in LightBurn, check the drawing, and save it again.");
        }
        if (project.MirrorX || project.MirrorY)
            notes.Add("This file was saved with a mirrored device origin. Check the position before cutting.");
        notes.Add($"Read as: LightBurn {project.AppVersion} file, origin {settings.LightBurnOrigin}, " +
                  $"workspace {settings.WorkspaceWidthMm:0.#} x {settings.WorkspaceHeightMm:0.#} mm, " +
                  "speed number used as percent.");

        return JobBuilder.Build(settings, name, pens, notes, allowMove: false) with { Thumbnail = project.Thumbnail };
    }

    /// <summary>
    /// Converts a point from LightBurn's workspace (millimetres from its origin corner)
    /// to page pixels (from the top-left, Y down).
    /// </summary>
    public static Point2 ToPagePixels(Point2 mm, LaserSettings settings, LightBurnOrigin origin)
    {
        double scale = settings.Dpi / 25.4;
        bool fromRight = origin is LightBurnOrigin.BottomRight or LightBurnOrigin.TopRight;
        bool fromBottom = origin is LightBurnOrigin.BottomLeft or LightBurnOrigin.BottomRight;
        return new Point2(
            (fromRight ? settings.WorkspaceWidthMm - mm.X : mm.X) * scale,
            (fromBottom ? settings.WorkspaceHeightMm - mm.Y : mm.Y) * scale);
    }

    /// <summary>Reads the lightBurnOrigin setting. Case, spaces and hyphens do not matter.</summary>
    public static LightBurnOrigin ParseOrigin(string text)
    {
        string compact = text.Replace("-", "").Replace(" ", "").ToLowerInvariant();
        return compact switch
        {
            "bottomleft" => LightBurnOrigin.BottomLeft,
            "topleft" => LightBurnOrigin.TopLeft,
            "bottomright" => LightBurnOrigin.BottomRight,
            "topright" => LightBurnOrigin.TopRight,
            _ => throw new InvalidOperationException(
                "lightBurnOrigin must be bottomLeft, topLeft, bottomRight or topRight."),
        };
    }

    private static PenWork PenFor(LbrnLayer layer, LaserSettings settings, LightBurnOrigin origin, List<string> notes)
    {
        if (layer.Speed > 100)
            notes.Add($"Layer {layer.Name} speed {layer.Speed:0.#} is above 100. Used 100.");

        PenWork pen = new()
        {
            Name = layer.Name,
            Detail = layer.Mode switch { "Cut" => "Line", "Scan" => "Fill", "Offset" => "Fill*", _ => layer.Mode },
            Power = Math.Clamp(layer.Power, 0, 100),
            Speed = Math.Clamp(layer.Speed, 0.1, 100),
            Passes = layer.Passes,
            Color = LightBurnPalette.ColorFor(layer.Index),
        };

        List<Point2> ToPixels(Subpath path) =>
            path.Points.Select(p => ToPagePixels(p, settings, origin)).ToList();

        switch (layer.Mode)
        {
            case "Cut":
                foreach (Subpath path in layer.Paths) pen.Cuts.Add(ToPixels(path));
                break;

            case "Scan" or "Offset":
                // LightBurn fills a layer as one picture: a shape inside another makes a hole.
                List<List<Point2>> rings = layer.Paths.Where(p => p.Closed).Select(ToPixels).ToList();
                int open = layer.Paths.Count(p => !p.Closed);
                if (open > 0) notes.Add($"Layer {layer.Name}: {open} open shape(s) can't be filled. Skipped.");
                if (layer.Mode == "Offset")
                    notes.Add($"Layer {layer.Name} is Offset Fill. It is engraved as a normal Fill.");
                if (rings.Count > 0) pen.Fills.Add(new FillRegion(rings, EvenOdd: true));
                break;

            default:
                notes.Add($"Layer {layer.Name} has an unknown mode \"{layer.Mode}\". Skipped.");
                break;
        }
        return pen;
    }
}
