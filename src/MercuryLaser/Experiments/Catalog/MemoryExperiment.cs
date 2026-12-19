using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 21: two jobs sent without Start, to see what the laser keeps and how its panel names them.</summary>
public static class MemoryExperiment
{
    /// <summary>Step 1's job name: E21S1 and the alphabet, 31 characters.</summary>
    public const string SquareName = "E21S1ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    /// <summary>Step 2's job name, with spaces and lower case.</summary>
    public const string CrossName = "E21S2 Mixed Case Name";

    /// <summary>
    /// For steps 1 to 3: jobs sent without Start stay in the laser if dad stops partway. How to
    /// clear them on the panel is not known, so Chris tells him.
    /// </summary>
    public const string HeldJobs = "If you stop before the last step, the jobs you sent stay in the laser. Tell Chris, who will say how to clear them.";

    private const double ShapeMm = 20;
    private const double GapMm = 10;

    // The cross goes on the same cardboard, to the right of the square, so step 1 asks for a piece that holds both.
    private static readonly string CardboardForBoth = ChrisAsksText.Cardboard + ". " + MaterialSize.Sentence(
        ExperimentLayout.LeftMm + 2 * ShapeMm + GapMm, ExperimentLayout.FrontMarginMm + ShapeMm, MercuryMachine.TableXmm, MercuryMachine.TableYmm);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        21, ExperimentGroup.OnlyWhenChrisAsks, "Does the laser keep jobs in its memory?",
        $"Two small line jobs sent without pressing Start: a square named {SquareName} (31 characters) and a cross named \"{CrossName}\" " +
        "(spaces and lower case). Are both kept and listed? How much of each name shows, and does the case survive? " +
        "Steps 3 and 4 send nothing: dad reads the panel, then runs each job from it, the square twice (one line or two tells whether a rerun lands on itself). " +
        "Steps 1 and 2 set StartAfterSending false, so the window says not to press Start, before and after sending. The manual says the machine has 16 MB of memory. " +
        "If dad stops after step 1, 2 or 3, the held jobs stay in the laser and a later Start may run them. How to clear them from the panel is not known: " +
        "Chris must find it (manual or panel) and tell him; steps 1 to 3 say so in their If something goes wrong.",
        true,
        [
            new ExperimentParameter("power", "Power of the square and the cross", ParameterUnit.Power, [10], 1, 100),
            new ExperimentParameter("speed", "Speed of the square and the cross", ParameterUnit.Speed, [20], 1, 90),
        ],
        [
            new ExperimentStep(
                "Send a square, do not start it",
                CardboardForBoth,
                [
                    ChrisAsksText.OnlyWhenAsked,
                    FillSettingsText.UntriedText,
                    "Put a piece of cardboard on the table at the front left.",
                ],
                [
                    "The head should not move. If it starts drawing anyway, let it finish and tell Chris.",
                    "Look at the laser's panel and write down exactly what it shows, letter by letter.",
                ],
                context => Build(context, cross: false),
                [ChrisAsksText.PanelError, HeldJobs]) { StartAfterSending = false, MaterialGivesSize = true },
            new ExperimentStep(
                "Send a cross, do not start it",
                "The same cardboard, still in place",
                [
                    "Leave the cardboard where it is.",
                ],
                [
                    "The head should not move. If it starts drawing anyway, let it finish and tell Chris.",
                    "Look at the laser's panel and write down exactly what it shows, letter by letter.",
                ],
                context => Build(context, cross: true),
                [ChrisAsksText.PanelError, HeldJobs]) { StartAfterSending = false },
            new ExperimentStep(
                "Read the jobs on the panel",
                "Paper and a pencil",
                [
                    "Nothing is sent in this step.",
                    "Use the buttons on the laser's panel to look through the jobs it has kept. If you are not sure which buttons to use, ask Chris.",
                ],
                [
                    "Write down how many jobs the panel lists.",
                    "Write down every name it shows, exactly as shown, letter by letter, with any spaces and small or capital letters. Tell Chris.",
                ],
                null,
                [ChrisAsksText.PanelError, HeldJobs]),
            new ExperimentStep(
                "Run the jobs from the panel",
                "The same cardboard, still in place, and paper and a pencil",
                [
                    "Nothing is sent in this step. Leave the cardboard where it is.",
                ],
                [
                    "On the panel, choose the cross job and press Start. Wait until it is done.",
                    "Then choose the square job and press Start. Wait until it is done.",
                    "Then press Start again for the square job.",
                    "If the panel does not let you choose a job, just press Start each time.",
                    "Write down what is drawn each time you pressed Start, in order: a cross, a square, or nothing.",
                    "The square drawn twice should land on itself. Tell Chris whether its lines look like one line or two lines side by side.",
                ],
                null,
                [ChrisAsksText.PanelError, ChrisAsksText.CardboardFire]),
        ]);

    private static LaserJob Build(ExperimentContext context, bool cross)
    {
        LaserSettings settings = context.Settings;
        int dpi = settings.Dpi;
        double power = context.Values.One("power"), speed = context.Values.One("speed");

        // Both jobs share one layout: the square on the left, the cross to its right.
        Point2 corner = ExperimentLayout.FrontLeftMm(settings, 2 * ShapeMm + GapMm, ShapeMm);
        double crossLeft = corner.X + ShapeMm + GapMm;
        WriterJob.CheckOnBed(settings, corner.X, corner.Y, crossLeft + ShapeMm, corner.Y + ShapeMm);

        List<List<Point2>> paths = cross
            ?
            [
                [new Point2(crossLeft, corner.Y + ShapeMm / 2), new Point2(crossLeft + ShapeMm, corner.Y + ShapeMm / 2)],
                [new Point2(crossLeft + ShapeMm / 2, corner.Y), new Point2(crossLeft + ShapeMm / 2, corner.Y + ShapeMm)],
            ]
            : [WriterJob.Square(corner.X, corner.Y, ShapeMm)];

        JobWriter writer = new(dpi, cross ? CrossName : SquareName, [PenSetting.FromPercent(speed, power)]);
        foreach (List<Point2> path in paths) writer.CutPath(1, WriterJob.Pixels(path, dpi));
        double rightMm = cross ? crossLeft + ShapeMm : corner.X + ShapeMm;
        byte[] bytes = writer.Finish(WriterJob.ParkX(settings, rightMm, dpi));

        string what = cross ? "A 20 mm cross" : "A 20 mm square outline";
        return WriterJob.Make(settings, bytes,
            [new PenSummary(1, cross ? "Cross" : "Square", "Line", power, speed, 1, $"line {paths.Count} path(s)", null)],
            [WriterJob.Lines(1, [.. paths])],
            $"{what}, near the front left of the table.",
            []);
    }
}
