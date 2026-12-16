using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Turns a LightBurn project into a job. Each LightBurn layer becomes a laser pen,
/// using the layer's own power, speed, pass count and order. Line layers are cut,
/// Fill layers are engraved. Why each rule is what it is: docs/decisions.md.
/// </summary>
public static class LightBurnConverter
{
    /// <summary>
    /// The newest LightBurn whose files this reader has been checked against. LightBurn's
    /// file format is not documented and changes without notice, so a file from anything
    /// newer gets a warning. Raise this after checking a file from a newer version.
    /// </summary>
    public const string NewestCheckedVersion = "2.2.02";

    /// <summary>True when a version such as "2.3.00" is newer than <see cref="NewestCheckedVersion"/>. Unreadable versions are not.</summary>
    public static bool IsNewerThanChecked(string appVersion)
    {
        if (!TryParseVersion(appVersion, out int[] saved) || !TryParseVersion(NewestCheckedVersion, out int[] known)) return false;
        for (int i = 0; i < Math.Max(saved.Length, known.Length); i++)
        {
            int savedPart = i < saved.Length ? saved[i] : 0, knownPart = i < known.Length ? known[i] : 0;
            if (savedPart != knownPart) return savedPart > knownPart;
        }
        return false;
    }

    private static bool TryParseVersion(string text, out int[] parts)
    {
        string[] pieces = text.Trim().Split('.');
        parts = new int[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            if (!int.TryParse(pieces[i], out parts[i]) || parts[i] < 0) return false;
        }
        return pieces.Length > 0;
    }

    /// <summary>What LightBurn writes as the device name when no device is set up.</summary>
    public const string NoDeviceName = "No Machine";

    /// <param name="units">
    /// The units LightBurn shows speeds and sizes in, so the report and notes use the same
    /// numbers the person typed. Null means mm/s and mm, the units the file stores. It does
    /// not change the job.
    /// </param>
    public static LaserJob Convert(LaserSettings settings, LbrnProject project, string name = "LightBurn",
                                   DisplayUnits? units = null)
    {
        DisplayUnits shown = units ?? DisplayUnits.Default;
        SpeedUnit unit = shown.Speed;
        if (project.PageNames.Count > 1)
        {
            throw new InvalidOperationException(
                $"This LightBurn file has {project.PageNames.Count} pages ({string.Join(", ", project.PageNames)}). " +
                "Laser Send only sends files with one page, so there is never a doubt about which page " +
                "goes to the laser. Put the work you want to send in a file that has a single page.");
        }

        LightBurnOrigin origin = ParseOrigin(settings.LightBurnOrigin);
        List<string> notes = [.. project.Notes];
        List<LbrnLayer> sent = [];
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
            sent.Add(layer);
        }

        // The resolution has to be known before anything is turned into pixels.
        List<LbrnLayer> engraved = sent.Where(l => IsFill(l) && l.Paths.Any(p => p.Closed)).ToList();
        ResolutionChoice resolution = LightBurnResolution.Choose(engraved, settings.Dpi);
        notes.AddRange(resolution.Warnings);
        notes.AddRange(LightBurnResolution.PulseNotes(sent));
        LaserSettings atDpi = settings.WithDpi(resolution.Dpi);

        List<PenWork> pens = [];
        foreach (LbrnLayer layer in sent)
        {
            PenWork pen = PenFor(layer, atDpi, origin, unit, notes);
            if (pen.HasWork) pens.Add(pen);
        }

        if (project.DeviceName.Equals(NoDeviceName, StringComparison.OrdinalIgnoreCase))
        {
            notes.Add("This file was saved with no machine chosen in LightBurn. Its place on the table may be wrong. " +
                      "Choose the laser in LightBurn, check the drawing, and save it again.");
        }
        if (OriginNote(project, origin) is string originNote) notes.Add(originNote);
        if (IsNewerThanChecked(project.AppVersion))
        {
            notes.Add($"This file was saved by LightBurn {project.AppVersion}. This program has only been checked with " +
                      $"LightBurn up to {NewestCheckedVersion}. Look closely at the picture of the job before sending.");
        }
        string readAs = $"Read as: LightBurn {project.AppVersion} file, origin {settings.LightBurnOrigin}, " +
                        $"workspace {shown.Distance.Size(settings.WorkspaceWidthMm, settings.WorkspaceHeightMm)}, " +
                        $"speeds in {unit.Label} where {unit.Write(MercuryMachine.TopSpeedMmPerSecond)} is the laser's 100%. " +
                        $"Resolution {resolution.Description}";

        return JobBuilder.Build(atDpi, name, pens, notes, allowMove: false, readAs, shown) with { Thumbnail = project.Thumbnail };
    }

    /// <summary>Fill and Offset Fill layers are engraved; their line interval sets the resolution.</summary>
    private static bool IsFill(LbrnLayer layer) => layer.Mode is "Scan" or "Offset";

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
    /// <summary>
    /// A warning when the file was saved for a different origin corner than the one the
    /// settings say to read it with, or null when they agree.
    ///
    /// LightBurn records the device's origin in the file as two flags, MirrorX and MirrorY.
    /// Neither flag set means front left. A file saved with the origin at back left has
    /// MirrorY set and MirrorX not (seen once). The right-hand corners have not been seen,
    /// so only "front left or not" is compared.
    /// </summary>
    public static string? OriginNote(LbrnProject project, LightBurnOrigin origin)
    {
        bool savedForFrontLeft = !project.MirrorX && !project.MirrorY;
        bool readAsFrontLeft = origin == LightBurnOrigin.BottomLeft;
        if (savedForFrontLeft == readAsFrontLeft) return null;

        string savedFor = savedForFrontLeft ? "the front left corner" : "a corner other than front left";
        return $"This file was saved in LightBurn with its origin at {savedFor}, but Laser Send reads drawings " +
               $"from the {CornerName(origin)} corner. It may come out flipped. Open it in LightBurn with the laser " +
               "chosen as the device, check how it looks, and save it again.";
    }

    /// <summary>The corner the way LightBurn's Device Settings shows it: the table seen from above, front toward you.</summary>
    public static string CornerName(LightBurnOrigin origin) => origin switch
    {
        LightBurnOrigin.TopLeft => "back left",
        LightBurnOrigin.TopRight => "back right",
        LightBurnOrigin.BottomRight => "front right",
        _ => "front left",
    };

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

    private static PenWork PenFor(LbrnLayer layer, LaserSettings settings, LightBurnOrigin origin, SpeedUnit unit,
                                  List<string> notes)
    {
        const double Top = MercuryMachine.TopSpeedMmPerSecond;
        const double Slowest = MercuryMachine.SlowestSpeedMmPerSecond;
        if (layer.Speed > Top)
        {
            notes.Add($"Layer {layer.Name} speed {unit.Write(layer.Speed)} is faster than the laser's top speed, " +
                      $"{unit.Write(Top)}. Used the top speed.");
        }
        // Half a step under the slowest still rounds to it, so only say so below that.
        if (layer.Speed < Slowest / 2)
        {
            notes.Add($"Layer {layer.Name} speed {unit.Write(layer.Speed)} is slower than the laser can go. " +
                      $"Used its slowest, {unit.Write(Slowest)}.");
        }
        double speed = Math.Clamp(layer.Speed, Slowest, Top);

        PenWork pen = new()
        {
            Name = layer.Name,
            Detail = layer.Mode switch { "Cut" => "Line", "Scan" => "Fill", "Offset" => "Fill*", _ => layer.Mode },
            Power = Math.Clamp(layer.Power, 0, 100),
            Speed = MercuryMachine.SpeedPercent(speed),
            SpeedMmPerSecond = speed,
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
