using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 3: a zero-power outline, to show where a job will land without marking the material.</summary>
public static class ShowWhereExperiment
{
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        3, ExperimentGroup.Everyday, "Show me where it will go",
        "One pen at power 0 traces a rectangle (line work only, no fill). Follows experiment 2: if power 1 left no mark, power 0 will not either. " +
        "Also depends on a job with only line work starting at all (experiment 4, step 1).",
        false,
        [
            new ExperimentParameter("power", "Power of the line", ParameterUnit.Power, [0], 0, 0),
            new ExperimentParameter("speed", "Speed of the line", ParameterUnit.Speed, [30], 1, 90),
            new ExperimentParameter("widthMm", "Width of the rectangle", ParameterUnit.Millimetres, [100], 10, 590),
            new ExperimentParameter("heightMm", "Depth of the rectangle", ParameterUnit.Millimetres, [60], 10, 400),
        ],
        [
            Step(1, "On paper or on the material", "A sheet of paper, or your material",
                "If the faintest-mark test (experiment 2) left no mark at the lowest square, put this straight on your material. If it did mark, use a sheet of paper first.",
                "Paper"),
            Step(2, "On the material", "Your material, in the place you want to work",
                "Put your material on the table where you want to work.",
                "Material", "If you already did this on your material, you are done."),
        ]);

    private static ExperimentStep Step(int number, string title, string material, string setUpFirst, string word, string? extraSetUp = null) => new(
        title,
        material,
        [
            setUpFirst,
            "Send the job and press Start on the laser.",
            .. (extraSetUp is null ? Array.Empty<string>() : [extraSetUp]),
        ],
        [
            "Watch the head as it moves around the rectangle. It should not leave a mark.",
            "Check that the rectangle is where you want your work to go.",
        ],
        context => Build(context, number, word),
        ["If the material gets marked, tell Chris what you see, and use paper from now on."],
        "Power 0 on a line-only job. If it marks, the lowest power is not really off.");

    private static LaserJob Build(ExperimentContext context, int step, string word)
    {
        double widthMm = context.Values.One("widthMm");
        double heightMm = context.Values.One("heightMm");
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, widthMm, heightMm);
        PenWork pen = ExperimentShapes.OutlineBox(context.Settings, "Outline", context.Values.One("power"), context.Values.One("speed"),
            corner.X, corner.Y, widthMm, heightMm);
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), [pen], [], allowMove: false);
    }
}
