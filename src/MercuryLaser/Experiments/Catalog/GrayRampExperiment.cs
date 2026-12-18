using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 23: ten bands side by side in 3D mode, from level 0 up, to see whether the
/// laser burns deeper for a higher level. The job's form is the old driver's, from captured jobs; it has not run.
/// </summary>
public static class GrayRampExperiment
{
    /// <summary>
    /// The lowest power that still gives ten different levels. Band n is 11 x n x top / 100
    /// (whole numbers), so the steps stay apart while 11 x top / 100 is at least 1, that is
    /// top at least 10. top = (power x 199 + 50) / 100 is 10 at power 5 and 8 at power 4.
    /// </summary>
    public const int MinPower = 5;

    /// <summary>
    /// The first setup line of every step in 3D mode (here and in experiment 25's step 2):
    /// nothing of it has run, so it waits for Chris.
    /// </summary>
    public const string WaitForChris = "Wait until Chris says to go ahead. Do not run this before then.";

    private const int Bands = 10;
    private const double BandMm = 5;
    private const double HeightMm = 20;

    /// <summary>Band n is sent at 11 x n percent of the darkest level the driver allows for the power.</summary>
    private const int LevelStepPercent = 11;

    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        23, ExperimentGroup.OnlyWhenChrisAsks, "Shades of gray",
        "3D mode gray ramp, pen 1, one job: ten 5 x 20 mm bands side by side, left to right, 50 x 20 mm in all, at the settings' DPI. " +
        "Levels chosen: band n is 11 x n percent of the driver's darkest level for the pen's power, top = (FS x 199 + 50) / 100. " +
        "At the default FS50 (top 100) that is bytes 0, 11, 22, 33, 44, 55, 66, 77, 88, 99, so the steps are even and the last is just under the top. " +
        $"Even steps are easy to read on wood. Power may not go below {MinPower}: " +
        "below that, top drops under 10 and neighboring bands get the same level. " +
        "Whether the laser reads a level as absolute power (level / 199) or relative to the pen's FS is open. " +
        "The limit check in experiments.json sees only the pen's FS, never the gray levels. " +
        "The row form is the old driver's, from jobs it printed to a file on 2026-12-18 (docs/job-format.md, section 6). None of it has run on the laser. " +
        "White is 0: band 1 (level 0) is sent as blank and the run-up margins are level 0 too. " +
        "Dad is told to press Stop if the first band or anything outside the bands burns. A burning first band has two causes, told apart under a loupe even on a stopped strip. " +
        "(1) The scale is inverted (the dark end comes out light): the run-up margins either side of the bands burn too, and band 1 is solid. " +
        "(2) Mirrored right-to-left rows (cause (b) below): the margins stay clean, band 1 burns on every second row only, and the far right band is light on every second row. " +
        "Outcomes: deeper toward the right = the premise holds. A jumbled pattern = the laser reads the rows in some other layout. An error on the panel = ESC %D refused in this form. " +
        "All one depth has two causes. (a) The levels are read as on or off: every row is the same under a loupe. " +
        "(b) The laser does not want right-to-left rows reversed, so every second row is mirrored and band n alternates between 11n and 11(9-n): " +
        "under a loupe the rows alternate light and dark, strongest at the two ends, and the strip has a faint pattern that is the same from both ends. " +
        "The job stays back and forth on purpose, so (b) can show.",
        true,
        [
            new ExperimentParameter("power", "Power of the whole ramp; the gray levels scale with it", ParameterUnit.Power, [50], MinPower, 100),
            new ExperimentParameter("speed", "Speed of the whole ramp", ParameterUnit.Speed, [20], 1, 90),
        ],
        [
            new ExperimentStep(
                "Ten shades on wood",
                "A piece of scrap wood, flat and held down",
                [
                    WaitForChris,
                    "Put the wood on the table at the front left.",
                ],
                [
                    "Ten bands are filled in side by side, left to right. The first band on the left stays blank on purpose.",
                    "When it is done, look at the bands and run a finger over them. Tell Chris whether they get darker or deeper from left to right, all look the same, get lighter from left to right, or look jumbled.",
                ],
                Build,
                [
                    "If the first band on the left burns, or marks appear to the left or right of the bands, press Stop on the laser and tell Chris.",
                    "If the laser shows an error on its screen, write down what it says, switch the laser off and on, and tell Chris.",
                    "If the wood smokes a lot or catches fire, press Stop on the laser and tell Chris.",
                ],
                "One job, pen 1. Compare band depths left to right."),
        ]);

    /// <summary>The level of each band, left to right, for a pen at <paramref name="penPower"/> percent.</summary>
    public static IReadOnlyList<byte> Levels(int penPower)
    {
        int top = MercuryMachine.GrayTop(penPower);
        return Enumerable.Range(0, Bands).Select(band => (byte)(LevelStepPercent * band * top / 100)).ToList();
    }

    private static LaserJob Build(ExperimentContext context)
    {
        LaserSettings settings = context.Settings;
        double power = context.Values.One("power");
        double speed = context.Values.One("speed");
        PenSetting pen = PenSetting.FromPercent(speed, power);
        IReadOnlyList<byte> levels = Levels(pen.PowerPercent);

        double widthMm = Bands * BandMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(settings, widthMm, HeightMm);
        int left = Px(settings, corner.X), topPx = Px(settings, corner.Y);
        int width = Px(settings, corner.X + widthMm) - left, height = Px(settings, corner.Y + HeightMm) - topPx;

        GrayBitmap ramp = new(width, height);
        List<IReadOnlyList<Point2>> bands = [];
        for (int band = 0; band < Bands; band++)
        {
            double bandLeftMm = corner.X + band * BandMm;
            int from = Px(settings, bandLeftMm) - left, to = Px(settings, bandLeftMm + BandMm) - left;
            for (int y = 0; y < height; y++)
            {
                for (int x = from; x < to; x++) ramp[x, y] = levels[band];
            }
            if (levels[band] > 0) bands.Add(RectangleMm(bandLeftMm, corner.Y, BandMm, HeightMm));
        }

        JobWriter writer = new(settings.Dpi, Self.Value.JobName(1, "Ramp"), [pen]);
        writer.EngraveGray(1, left, topPx, ramp);
        double rightMm = corner.X + widthMm;
        int? parkAtPageX = settings.ParkTopRight ? Px(settings, Math.Min(rightMm + 10, MercuryMachine.TableXmm)) : null;

        StringBuilder report = new();
        report.AppendLine($"Pen 1: power {pen.PowerPercent}, speed {pen.SpeedTenths / 10.0:0.#}, gray levels {string.Join(", ", levels)} (3D mode, not run yet).");
        string placement = $"Drawing: {widthMm:0.#} x {HeightMm:0.#} mm, top-left corner at {corner.X:0.#}, {corner.Y:0.#} mm from the laser's home corner. {settings.Dpi} DPI.";
        report.AppendLine(placement);
        double bedWidthMm = Math.Min(settings.WorkspaceWidthMm, MercuryMachine.TableXmm);
        double bedDepthMm = Math.Min(settings.WorkspaceHeightMm, MercuryMachine.TableYmm);
        return new LaserJob(writer.Finish(parkAtPageX), report.ToString())
        {
            Pens = [new PenSummary(1, "Gray ramp", "Fill", pen.PowerPercent, pen.SpeedTenths / 10.0, 1,
                $"engrave {widthMm:0.#} x {HeightMm:0.#} mm in {Bands} gray levels", null)],
            Placement = placement,
            // The bands that burn, as filled rectangles. The picture has no shades, so the
            // blank first band is left out.
            Picture = new JobPicture(bedWidthMm, bedDepthMm,
                [new PictureShape(1, null, Filled: true, EvenOdd: false, bands)]),
        };
    }

    private static List<Point2> RectangleMm(double leftMm, double topMm, double widthMm, double heightMm) =>
    [
        new Point2(leftMm, topMm), new Point2(leftMm + widthMm, topMm), new Point2(leftMm + widthMm, topMm + heightMm),
        new Point2(leftMm, topMm + heightMm), new Point2(leftMm, topMm),
    ];

    private static int Px(LaserSettings settings, double mm) => (int)Math.Round(ExperimentLayout.Px(settings, mm));
}
