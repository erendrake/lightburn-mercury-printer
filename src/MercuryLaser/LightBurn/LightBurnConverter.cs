using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Imaging;
using MercuryLaser.Machine;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Turns a LightBurn project into a job. Each LightBurn layer becomes a laser pen,
/// using the layer's own power, speed, pass count and order. Line layers are cut,
/// Fill layers are engraved, and Image layers' pictures are engraved as dots
/// or, in Grayscale, as depth. Why each rule is what it is: docs/decisions.md.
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
        Dictionary<LbrnLayer, DitherMethod?> dithers = [];      // null: Grayscale, engraved as depth
        foreach (LbrnLayer layer in project.Layers.OrderBy(l => l.Priority).ThenBy(l => l.Index))
        {
            if (!layer.HasShapes || layer.Kind == LayerKind.Tool) continue;
            if (!layer.Output)
            {
                notes.Add($"Layer {layer.Name} has output switched off. Skipped.");
                continue;
            }
            if (layer.Kind == LayerKind.Image)
            {
                if (layer.Images.Count == 0)
                {
                    notes.Add($"Layer {layer.Name} is an Image layer with no pictures on it. Skipped.");
                    continue;
                }
                DitherMethod? dither = null;
                if (!LightBurnImageMode.IsGrayscale(layer))
                {
                    dither = LightBurnImageMode.Choose(layer, notes);
                    if (dither is null) continue;
                }
                dithers[layer] = dither;
            }
            sent.Add(layer);
        }

        // The resolution has to be known before anything is turned into pixels.
        List<LbrnLayer> engraved = sent.Where(l => (l.IsFill && l.Paths.Any(p => p.Closed)) || dithers.ContainsKey(l)).ToList();
        ResolutionChoice resolution = LightBurnResolution.Choose(engraved, settings.Dpi);
        notes.AddRange(resolution.Warnings);
        notes.AddRange(LightBurnResolution.PulseNotes(sent));
        LaserSettings atDpi = settings.WithDpi(resolution.Dpi);

        List<PenWork> pens = [];
        List<string> atZero = [];
        foreach (LbrnLayer layer in sent)
        {
            PenWork pen = PenFor(layer, atDpi, origin, shown, notes, dithers.GetValueOrDefault(layer));
            if (!pen.HasWork) continue;
            pens.Add(pen);
            if (PenSetting.FromPercent(pen.Speed, pen.Power).PowerPercent == 0) atZero.Add(layer.Name);
        }
        if (atZero.Count > 0)
        {
            // Seen on 2026-12-21: an outline at power 0 burned (docs/testing.md, experiment 3).
            string which = atZero.Count == 1 ? $"Layer {atZero[0]} has its" : $"Layers {string.Join(", ", atZero)} have their";
            throw new InvalidOperationException(
                $"{which} power at 0. The laser does not turn off at 0 and would still burn there. " +
                "If it should not be burned, switch off Output for that layer in LightBurn. " +
                "If it should be, give it a power. Then save.");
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
        if (origin != LightBurnOrigin.BottomLeft && pens.Any(p => p.Images.Count > 0))
        {
            // Which way up a stored picture goes was seen in a front-left file only (LbrnImage.PixelsToWorkspace).
            notes.Add($"This file has pictures and was saved with LightBurn's origin at the {CornerName(origin)} corner. " +
                      "Pictures have only been checked in files saved with the origin at front left, so these may come out " +
                      "upside down or mirrored. Try it on scrap first.");
        }
        if (IsNewerThanChecked(project.AppVersion))
        {
            notes.Add($"This file was saved by LightBurn {project.AppVersion}. This program has only been checked with " +
                      $"LightBurn up to {NewestCheckedVersion}. Look closely at the picture of the job before sending.");
        }
        string onlyPage = pages is null ? "" : $", {pages.Describe()} only";
        string readAs = $"Read as: LightBurn {project.AppVersion} file{onlyPage}, origin {CornerName(origin)} (as saved in the file), " +
                        $"workspace {shown.Distance.Size(settings.WorkspaceWidthMm, settings.WorkspaceHeightMm)}, " +
                        $"speeds in {unit.Label} where {unit.Write(MercuryMachine.TopSpeedMmPerSecond)} is the laser's 100%. " +
                        $"Resolution {resolution.Description}{LightBurnKerf.Describe(sent, shown.Distance)}";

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
        double mmPerPixel = Length.MillimetresPerInch / settings.Dpi;
        Point2 pixels = ToPagePixels(new Point2(0, 0), settings, origin);
        return new OriginMark(
            new Point2(pixels.X * mmPerPixel, pixels.Y * mmPerPixel),
            CornerName(origin),
            XToTheRight: origin is LightBurnOrigin.BottomLeft or LightBurnOrigin.TopLeft,
            YTowardTheBack: origin is LightBurnOrigin.BottomLeft or LightBurnOrigin.BottomRight);
    }

    /// <summary>
    /// Converts a point from LightBurn's workspace (millimetres from its origin corner)
    /// to page pixels (from the top-left, Y down).
    /// </summary>
    public static Point2 ToPagePixels(Point2 mm, LaserSettings settings, LightBurnOrigin origin) =>
        PageTransform(settings, origin).Apply(mm);

    /// <summary>The same conversion as <see cref="ToPagePixels"/>, as a transform.</summary>
    public static Affine PageTransform(LaserSettings settings, LightBurnOrigin origin)
    {
        double scale = settings.Dpi / Length.MillimetresPerInch;
        bool fromRight = origin is LightBurnOrigin.BottomRight or LightBurnOrigin.TopRight;
        bool fromBottom = origin is LightBurnOrigin.BottomLeft or LightBurnOrigin.BottomRight;
        return Affine.ScaleThenMove(
            fromRight ? -scale : scale, fromBottom ? -scale : scale,
            fromRight ? settings.WorkspaceWidthMm * scale : 0, fromBottom ? settings.WorkspaceHeightMm * scale : 0);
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

    /// <summary>How far off the speed asked for, as a share, a layer may run before the person is told.</summary>
    private const double SpeedChangeWorthSaying = 0.10;

    /// <param name="dither">For an Image layer: how its pictures become dots. Null for depth (Grayscale).</param>
    private static PenWork PenFor(LbrnLayer layer, LaserSettings settings, LightBurnOrigin origin, DisplayUnits shown,
                                  List<string> notes, DitherMethod? dither)
    {
        SpeedUnit unit = shown.Speed;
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
        // Slow speeds are few and far apart: 1.7 mm/s goes out as 2.1, and a cut may not go through.
        double stepped = MercuryMachine.SteppedSpeed(speed);
        double change = stepped / layer.Speed - 1;
        // Past either end of the range has its own note, above.
        if (layer.Speed is >= Slowest / 2 and <= Top && Math.Abs(change) > SpeedChangeWorthSaying)
        {
            notes.Add($"Layer {layer.Name} speed {unit.Write(layer.Speed)} is not one the laser has. The nearest is " +
                      $"about {unit.Write(stepped)}, {Math.Abs(change) * 100:0}% {(change > 0 ? "faster" : "slower")}.");
        }

        PenWork pen = new()
        {
            Name = layer.Name,
            Detail = layer.Kind switch { LayerKind.Line => "Line", LayerKind.Fill => "Fill", LayerKind.OffsetFill => "Fill*", _ => layer.Mode },
            Power = Math.Clamp(layer.Power, 0, 100),
            Speed = MercuryMachine.SpeedPercent(speed),
            SpeedMmPerSecond = speed,
            Passes = layer.Passes,
            Color = LightBurnPalette.ColorFor(layer.Index),
        };

        List<Point2> ToPixels(Subpath path) =>
            path.Points.Select(p => ToPagePixels(p, settings, origin)).ToList();

        if (layer.Kind != LayerKind.Image && layer.Images.Count > 0)
        {
            notes.Add($"Layer {layer.Name} has {layer.Images.Count} picture(s) on it, but it is not an Image layer. " +
                      "The pictures were skipped.");
        }

        if (layer.Kind != LayerKind.Line && layer.KerfMm != 0)
        {
            notes.Add($"Layer {layer.Name} has a kerf offset of {shown.Distance.WriteFine(layer.KerfMm)}, but kerf only " +
                      "works on Line layers. It was engraved without it.");
        }

        switch (layer.Kind)
        {
            case LayerKind.Line:
                foreach (Subpath path in LightBurnKerf.Apply(layer, settings.Dpi, shown.Distance, notes)) pen.Cuts.Add(ToPixels(path));
                break;

            case LayerKind.Fill or LayerKind.OffsetFill:
                // LightBurn fills a layer as one picture: a shape inside another makes a hole.
                List<List<Point2>> rings = layer.Paths.Where(p => p.Closed).Select(ToPixels).ToList();
                int open = layer.Paths.Count(p => !p.Closed);
                if (open > 0) notes.Add($"Layer {layer.Name}: {open} open shape(s) can't be filled. Skipped.");
                if (layer.Kind == LayerKind.OffsetFill)
                    notes.Add($"Layer {layer.Name} is Offset Fill. It is engraved as a normal Fill.");
                if (rings.Count > 0) pen.Fills.Add(new FillRegion(rings, EvenOdd: true));
                break;

            case LayerKind.Image:
                AddImages(pen, layer, PageTransform(settings, origin), dither, notes);
                break;

            default:
                notes.Add($"Layer {layer.Name} has an unknown mode \"{layer.Mode}\". Skipped.");
                break;
        }
        return pen;
    }

    /// <summary>Places an Image layer's pictures on the page, with LightBurn's adjustments applied.</summary>
    private static void AddImages(PenWork pen, LbrnLayer layer, Affine toPage, DitherMethod? dither, List<string> notes)
    {
        // Levels are parts of the pen's power, which is Max Power, so white is Min Power as a part of that.
        double whiteShare = layer.Power > 0 ? Math.Clamp(layer.MinPower / layer.Power, 0, 1) : 0;
        byte whiteLevel = (byte)Math.Round(whiteShare * MercuryMachine.DeepestLevel);

        if (layer.Paths.Count > 0)
            notes.Add($"Layer {layer.Name} is an Image layer but also has {layer.Paths.Count} outline(s) on it. Only its pictures were engraved.");

        int flat = 0;
        foreach (LbrnImage image in layer.Images)
        {
            Affine imageToPage = image.PixelsToWorkspace.Then(toPage);
            if (Math.Abs(imageToPage.M11 * imageToPage.M22 - imageToPage.M12 * imageToPage.M21) < 1e-12)
            {
                flat++;
                continue;
            }
            pen.Images.Add(new PlacedImage(image.Adjustments.Apply(image.Pixels), imageToPage, dither) { WhiteLevel = whiteLevel });
        }
        if (flat > 0) notes.Add($"Layer {layer.Name}: {flat} picture(s) squashed flat (no width or no height). Skipped.");

        if (layer.Images.Any(i => i.Adjustments.ChangesTones))
        {
            notes.Add($"Layer {layer.Name}: a picture has its brightness, contrast or gamma changed in LightBurn. " +
                      "Laser Send makes the same kind of change, but not exactly the same. Compare the result with LightBurn's preview.");
        }
        if (layer.Images.Any(i => i.Adjustments.Enhances))
            notes.Add($"Layer {layer.Name}: a picture has Enhance turned on in LightBurn. Laser Send does not do that, so it was engraved without it.");
    }
}
