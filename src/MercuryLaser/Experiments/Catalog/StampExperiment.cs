using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 25: a stamp. Text inside an oval stands; everything else in the picture is burned
/// away. Step 1 burns it flat in the plain fill that has run before, so there is always a result
/// to compare. Step 2 burns it in 3D mode with a sloped shoulder (<see cref="StampShoulder"/>),
/// whose slope is our own. The window hands in the artwork (<see cref="ExperimentContext.Stamp"/>);
/// without it, as on the command line, the picture is <see cref="StampArtwork.Default"/>.
/// </summary>
public static class StampExperiment
{
    /// <summary>The experiment's number, which the window looks for to show the stamp fields.</summary>
    public const int Number = 25;

    /// <summary>The largest stamp picture, oval and border included, in mm.</summary>
    public const double MaxWidthMm = 200;

    /// <inheritdoc cref="MaxWidthMm"/>
    public const double MaxHeightMm = 150;

    /// <summary>Lowest power allowed: under it there are too few gray levels for the slope of step 2.</summary>
    public const int MinPower = 5;

    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        Number, ExperimentGroup.Stamps, "Stamp test",
        "Stamp picture: the text (the window draws it with System.Drawing at the job DPI, 8 mm cap height) inside an elliptical ring, " +
        "inner edge the ellipse through the corners of the text box grown by marginMm, outer edge that ellipse with ringMm added to both semi-axes, then marginMm of border. " +
        "So the ring is ringMm wide only at its four ends and thinner on the diagonals: about 1.5 percent for the T, about 9 percent for TEST, up to about 30 percent for the longest text that fits. " +
        "Everything not standing in that picture is burned, border included, so the burned area is the picture's box, front left. " +
        "The command line has no fonts and uses a block T (StampArtwork.Default), about 33 x 26 mm with the default margin and ring. " +
        "Pen 1, one job per step. Step 1: plain fill (ESC %A) of the inverted picture, no slope. " +
        "Step 2: 3D mode (ESC %D), one level per pixel: the chamfer distance to the nearest standing pixel gives the shoulder step, " +
        "0 to 15 evenly across width = depth / tan(angle), 15 beyond, levels by MercuryMachine.GrayLevel for the pen's FS. " +
        "The step is round(15 d / width), so pixels closer than width / 30 get step 0 and stay standing: on a wide shoulder the letters come out slightly fatter than in step 1 " +
        "(about 0.1 mm at 30 degrees, 2 mm deep, 500 DPI). " +
        "Depth only sets the slope's width; how deep a level burns is not known, so it does not set the power. " +
        "The old driver's own stamp mode slopes over 4 pixels inside the burned edge; this slope is wider and ours. 3D mode itself works (experiment 23, now retired, and dad's Grayscale pictures); only the slope is untried. " +
        "Mirror flips both steps left to right. Pictures over 200 x 150 mm are refused.",
        false,
        [
            new ExperimentParameter("power", "Power of the burn; in step 2 the gray levels scale with it", ParameterUnit.Power, [50], MinPower, 100),
            new ExperimentParameter("speed", "Speed of the burn", ParameterUnit.Speed, [20], 1, 90),
            new ExperimentParameter("marginMm", "Space between the text and the oval, and around the oval", ParameterUnit.Millimetres, [StampArtwork.DefaultMarginMm], 1, 20),
            new ExperimentParameter("ringMm", "Width of the oval", ParameterUnit.Millimetres, [StampArtwork.DefaultRingMm], 1, 10),
        ],
        [
            new ExperimentStep(
                "The stamp, flat",
                "A piece of stamp rubber, or scrap wood to try it on, flat and held down",
                [
                    "Type the words for the stamp in the box, or keep TEST. Leave the other boxes as they are unless Chris says otherwise.",
                    "Put the rubber or wood on the table at the front left.",
                ],
                [
                    "Everything around the words and the oval is filled in. The words and the oval are left standing.",
                    "When it is done, run a finger over it. Tell Chris how deep the filled area is and whether the edges of the letters are clean.",
                ],
                context => Build(context, 1),
                [
                    "If the words or the oval burn, press Stop on the laser and tell Chris.",
                    "If the rubber or wood smokes a lot or catches fire, press Stop on the laser and tell Chris.",
                ],
                "Plain fill of the inverted picture, the form that has already run."),
            new ExperimentStep(
                "The stamp with sloped sides",
                "A new piece of the same rubber or wood, flat and held down",
                [
                    ChrisAsksText.WaitForChris,
                    "Keep the same words and boxes as in step 1, so the two can be compared.",
                    "Put the new piece on the table at the front left.",
                ],
                [
                    "Everything around the words and the oval is filled in again. Right next to the letters it should be shallow, and deeper further away.",
                    "When it is done, compare it with the piece from step 1. Tell Chris whether the sides of the letters slope, look the same as step 1, or look jumbled.",
                ],
                context => Build(context, 2),
                [
                    "If the words or the oval burn, press Stop on the laser and tell Chris.",
                    "If the laser shows an error on its screen, write down what it says, switch the laser off and on, and tell Chris.",
                    "If the rubber or wood smokes a lot or catches fire, press Stop on the laser and tell Chris.",
                ],
                "3D mode with the shoulder. 3D mode has run (experiment 23); the slope is ours and has not."),
        ])
    {
        Version = 2,
    };

    /// <summary>Refuses a stamp picture over <see cref="MaxWidthMm"/> x <see cref="MaxHeightMm"/>, saying how big it would be.</summary>
    /// <remarks>
    /// Sizes are first rounded to a thousandth of a mm, so pixel arithmetic a hair over a whole
    /// number does not count, then shown rounded up, so a stamp over the limit never reads as the
    /// limit itself. The window's check before drawing and the job's check both come here.
    /// </remarks>
    public static void CheckSize(double widthMm, double heightMm)
    {
        double width = Math.Round(widthMm, 3), height = Math.Round(heightMm, 3);
        if (width <= MaxWidthMm && height <= MaxHeightMm) return;
        throw new InvalidOperationException(
            $"The stamp would be {Math.Ceiling(width):0} x {Math.Ceiling(height):0} mm. Make the text shorter; the stamp may be up to {MaxWidthMm:0} x {MaxHeightMm:0} mm.");
    }

    private static LaserJob Build(ExperimentContext context, int step)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        StampInput stamp = context.Stamp ?? new StampInput(
            StampArtwork.Default(dpi, context.Values.One("marginMm"), context.Values.One("ringMm")),
            StampShoulder.DefaultAngleDegrees, StampShoulder.DefaultDepthMm, Mirror: false);
        MonoBitmap picture = stamp.Mirror ? StampArtwork.Mirrored(stamp.Standing) : stamp.Standing;

        double widthMm = Length.Millimetres(picture.Width, dpi), heightMm = Length.Millimetres(picture.Height, dpi);
        CheckSize(widthMm, heightMm);
        PenSetting pen = PenSetting.FromPercent(context.Values.One("speed"), context.Values.One("power"));
        Point2 corner = ExperimentLayout.FrontLeftMm(context, widthMm, heightMm);
        double rightMm = corner.X + widthMm;
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, rightMm, corner.Y + heightMm);
        int left = (int)Math.Round(ExperimentLayout.Px(settings, corner.X));
        int top = (int)Math.Round(ExperimentLayout.Px(settings, corner.Y));

        string word = step == 1 ? "Plain" : "Slope";
        JobWriter writer = new(dpi, Self.Value.JobName(step, word), [pen]);
        Func<int, int, bool> burns;
        string how;
        if (step == 1)
        {
            MonoBitmap background = StampArtwork.Inverted(picture);
            writer.EngraveBitmap(1, left, top, background);
            burns = (x, y) => background[x, y];
            how = "plain fill, no slope";
        }
        else
        {
            GrayBitmap shoulder = StampShoulder.Burn(picture, stamp.AngleDegrees, stamp.DepthMm, dpi, pen.PowerPercent);
            writer.EngraveGray(1, left, top, shoulder);
            burns = (x, y) => shoulder[x, y] != 0;
            int widthPx = StampShoulder.WidthPx(stamp.AngleDegrees, stamp.DepthMm, dpi);
            how = $"3D mode, shoulder {stamp.AngleDegrees:0.#} degrees for {stamp.DepthMm:0.##} mm deep, {widthPx} px wide, " +
                  $"levels up to {MercuryMachine.GrayLevel(15, pen.PowerPercent)}";
        }

        int? parkAtPageX = WriterJob.ParkX(settings, rightMm, dpi);

        StringBuilder report = new();
        report.AppendLine($"Pen 1: power {pen.PowerPercent}, speed {pen.SpeedTenths / 10.0:0.#}, {how}{(stamp.Mirror ? ", mirrored" : "")}.");
        string placement = $"Drawing: {widthMm:0.#} x {heightMm:0.#} mm, top-left corner at {corner.X:0.#}, {corner.Y:0.#} mm from the laser's home corner. {dpi} DPI.";
        report.AppendLine(placement);
        BedInUse bed = JobBuilder.Bed(settings);
        return new LaserJob(writer.Finish(parkAtPageX), report.ToString())
        {
            Pens = [new PenSummary(1, "Stamp", "Fill", pen.PowerPercent, pen.SpeedTenths / 10.0, 1,
                $"burn away {widthMm:0.#} x {heightMm:0.#} mm around the text, {how}", null)],
            Placement = placement,
            // Where it burns, as rectangles. The picture has no shades, so step 2's slope does not show.
            Picture = new JobPicture(bed.WidthMm, bed.DepthMm,
                [new PictureShape(1, null, Filled: true, EvenOdd: false, BurnedAreaMm(picture.Width, picture.Height, burns, left, top, dpi))]),
        };
    }

    /// <summary>
    /// The burning pixels as rectangles in mm on the table: runs along each row, with a run that
    /// repeats on the next rows merged into one taller rectangle. The rectangles do not overlap.
    /// </summary>
    private static List<IReadOnlyList<Point2>> BurnedAreaMm(int width, int height, Func<int, int, bool> burns, int left, int top, int dpi)
    {
        List<IReadOnlyList<Point2>> rectangles = [];
        Dictionary<(int From, int To), int> open = [];          // a run and the row it started on
        for (int y = 0; y <= height; y++)
        {
            Dictionary<(int From, int To), int> next = [];
            for (int x = 0; y < height && x < width; x++)
            {
                if (!burns(x, y)) continue;
                int from = x;
                while (x + 1 < width && burns(x + 1, y)) x++;
                (int From, int To) run = (from, x);
                next[run] = open.TryGetValue(run, out int startRow) ? startRow : y;
            }

            foreach (KeyValuePair<(int From, int To), int> ended in open)
            {
                if (next.ContainsKey(ended.Key)) continue;
                rectangles.Add(RectangleMm(left + ended.Key.From, top + ended.Value, left + ended.Key.To + 1, top + y, dpi));
            }

            open = next;
        }

        return rectangles;
    }

    private static List<Point2> RectangleMm(int leftPx, int topPx, int rightPx, int bottomPx, int dpi)
    {
        double l = Length.Millimetres(leftPx, dpi), t = Length.Millimetres(topPx, dpi), r = Length.Millimetres(rightPx, dpi), b = Length.Millimetres(bottomPx, dpi);
        return [new Point2(l, t), new Point2(r, t), new Point2(r, b), new Point2(l, b), new Point2(l, t)];
    }
}
