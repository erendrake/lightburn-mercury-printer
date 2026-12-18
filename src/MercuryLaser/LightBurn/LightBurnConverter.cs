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
        if (!project.PageShapesKnown)
        {
            throw new InvalidOperationException(
                $"This LightBurn file has pages ({string.Join(", ", project.PageNames)}) stored in a way Laser Send " +
                "has not seen before, so it cannot tell which shapes are on which page. Put the work you want to " +
                "send in a file that has a single page.");
        }
        DrawingPages? pages = project.PageNames.Count > 1
            ? new DrawingPages(project.PageNames, project.Page, project.SavedPage)
            : null;

        LightBurnOrigin origin = OriginOf(project);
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

        if (pages is not null && pens.Count == 0)
        {
            throw new InvalidOperationException(
                $"There is nothing to cut or engrave on {pages.Describe()}. Choose another page.");
        }

        if (project.DeviceName.Equals(NoDeviceName, StringComparison.OrdinalIgnoreCase))
        {
            notes.Add("This file was saved with no machine chosen in LightBurn. Its place on the table may be wrong. " +
                      "Choose the laser in LightBurn, check the drawing, and save it again.");
        }
        if (OriginNote(origin) is string originNote) notes.Add(originNote);
        if (IsNewerThanChecked(project.AppVersion))
        {
            notes.Add($"This file was saved by LightBurn {project.AppVersion}. This program has only been checked with " +
                      $"LightBurn up to {NewestCheckedVersion}. Look closely at the picture of the job before sending.");
        }
        string onlyPage = pages is null ? "" : $", {pages.Describe()} only";
        string readAs = $"Read as: LightBurn {project.AppVersion} file{onlyPage}, origin {CornerName(origin)} (as saved in the file), " +
                        $"workspace {shown.Distance.Size(settings.WorkspaceWidthMm, settings.WorkspaceHeightMm)}, " +
                        $"speeds in {unit.Label} where {unit.Write(MercuryMachine.TopSpeedMmPerSecond)} is the laser's 100%. " +
                        $"Resolution {resolution.Description}";

        CutOrder cutOrder = !project.InnerShapesFirst ? CutOrder.AsListed
                          : project.OrderByLayer ? CutOrder.InnerFirstInEachLayer
                          : CutOrder.InnerFirst;
        LaserJob job = JobBuilder.Build(atDpi, name, pens, notes, allowMove: false, readAs, shown, cutOrder: cutOrder);
        return job with
        {
            Pages = pages,
            // LightBurn's picture shows the page that was showing at the save, so it is only shown with that page.
            Thumbnail = project.Page == project.SavedPage ? project.Thumbnail : null,
            Origin = $"LightBurn's 0, 0 is the {CornerName(origin)} corner of the table. That is how this file was saved.",
            Picture = job.Picture is JobPicture picture ? picture with { Origin = MarkFor(atDpi, origin) } : null,
        };
    }

    /// <summary>Where that corner is on the laser's table and which way the numbers grow, for the picture of the job.</summary>
    public static OriginMark MarkFor(LaserSettings settings, LightBurnOrigin origin)
    {
        double mmPerPixel = 25.4 / settings.Dpi;
        Point2 pixels = ToPagePixels(new Point2(0, 0), settings, origin);
        return new OriginMark(
            new Point2(pixels.X * mmPerPixel, pixels.Y * mmPerPixel),
            CornerName(origin),
            XToTheRight: origin is LightBurnOrigin.BottomLeft or LightBurnOrigin.TopLeft,
            YTowardTheBack: origin is LightBurnOrigin.BottomLeft or LightBurnOrigin.BottomRight);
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

    /// <summary>
    /// The corner the file was saved for, read from its MirrorX and MirrorY flags.
    ///
    /// LightBurn saves positions as distances from the device's origin corner, and the
    /// flags say which corner that is. Neither flag means front left (seen in a device
    /// export and in files saved with no machine). MirrorY alone means back left (seen in
    /// files from Chris's device). MirrorX is taken to mean a right-hand corner by the
    /// same pattern, but no such file has been seen: see <see cref="OriginNote"/>.
    /// </summary>
    public static LightBurnOrigin OriginOf(LbrnProject project) => (project.MirrorX, project.MirrorY) switch
    {
        (false, false) => LightBurnOrigin.BottomLeft,
        (false, true) => LightBurnOrigin.TopLeft,
        (true, false) => LightBurnOrigin.BottomRight,
        (true, true) => LightBurnOrigin.TopRight,
    };

    /// <summary>
    /// A warning for a file saved for one of the right-hand corners, or null for the left-hand
    /// ones. Only the left-hand corners have been seen in real files, so a right-hand one is
    /// read by the same pattern but may come out mirrored.
    /// </summary>
    public static string? OriginNote(LightBurnOrigin origin)
    {
        if (origin is LightBurnOrigin.BottomLeft or LightBurnOrigin.TopLeft) return null;

        return $"This file was saved in LightBurn with its origin at the {CornerName(origin)} corner. Laser Send has " +
               "only been checked with the back left and front left corners, so this one may come out mirrored. " +
               "Look closely at the picture of the job. If it is wrong, set the origin in LightBurn to a left-hand " +
               "corner and save the file again.";
    }

    /// <summary>The corner the way LightBurn's Device Settings shows it: the table seen from above, front toward you.</summary>
    public static string CornerName(LightBurnOrigin origin) => origin switch
    {
        LightBurnOrigin.TopLeft => "back left",
        LightBurnOrigin.TopRight => "back right",
        LightBurnOrigin.BottomRight => "front right",
        _ => "front left",
    };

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
