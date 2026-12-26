using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 17: the same square, filled top down and then bottom up, with a notch that would show a mirror.</summary>
public static class BottomUpExperiment
{
    private const double SquareMm = 12.5;
    // Moved back from the usual spot, for both steps. If the laser ignores the minus sign of a bottom-up row step,
    // the rows would run forward from the front edge of the square, and this keeps them on the table.
    private const double BackOffMm = 15;
    // An L shaped hole, in mm from the square's top left. It is not symmetric either way.
    private static readonly (double X, double Y)[] Notch = [(3, 2.5), (5, 2.5), (5, 7.5), (8, 7.5), (8, 9.5), (3, 9.5), (3, 2.5)];
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        17, ExperimentGroup.FillSettings, "Filling the other way",
        "Step 1 is the old driver's order, top to bottom. Step 2 sets BottomUp: the same rows, last to first, with negative row steps. " +
        "The square is 12.5 mm with an L shaped hole, 15 mm further back than usual in both steps (its front edge 25 mm from the front of a 410 mm bed) in case the laser drops the sign of the negative row step, so a mirror or a flip would show. Both burn the same pixels. " +
        "How the old driver writes bottom up is a guess; if the laser refuses a negative step the area may come out squashed or on one line. Compare the brown haze the smoke leaves on the wood around the fill. Not run on the laser. " +
        "Step 2's rows are the form engraveOrder frontToBack sends inside each fill (D60, through JobOptions.For), so this also answers what D60 leaves open: " +
        "whether the laser takes a backward row step, whether the rows line up, and whether running with the airflow really leaves less stain. " +
        "D60's ordering of fills across layers is not tested here: this job has one fill. " +
        "Both steps set their row order themselves, so the engraveOrder setting does not change this job: step 1 is top down and step 2 bottom up either way.",
        false,
        [
            new ExperimentParameter("power", "Power of the fill", ParameterUnit.Power, [30], 1, 100),
            new ExperimentParameter("speed", "Speed of the fill", ParameterUnit.Speed, [50], 1, 90),
        ],
        [
            Step(1, "Square, the usual way", "The usual way: from the back to the front.", "Down",
                 "Default row order. Step 2's picture must match this one."),
            Step(2, "Square, the other way", "This job fills the other way round, from the front to the back.", "Up",
                 "BottomUp is a guess at the driver's form. If the area is squashed or on one line, the form is wrong."),
        ]);

    private static ExperimentStep Step(int number, string title, string how, string word, string forChris) => new(
        title,
        FillSettingsText.Wood,
        FillSettingsText.SetUp(number, timed: false, untried: number == 2),
        [
            "A filled square with an L shaped hole in it.",
            how,
            "When it is done, look at the wood around the square. Is there a brown haze on it? Above the square, below it, or both? Tell Chris.",
            number == 1
                ? "Keep the piece for later."
                : "Put the two pieces side by side with the pencil numbers in the same corner. Is the L the same way round on both? Is the second square as big as the first and filled all the way? Which piece has less haze? Tell Chris.",
        ],
        context => Build(context, number, word),
        ["If the head hits the side, or the picture comes out squashed or on one line, press Stop on the laser and tell Chris.", .. FillSettingsText.IfFire],
        forChris);

    private static LaserJob Build(ExperimentContext context, int step, string word)
    {
        // The room in front is asked for with the square, so dragging the square cannot use it up.
        Point2 corner = ExperimentLayout.FrontLeftMm(context, SquareMm, SquareMm + BackOffMm);
        List<Point2> hole = Notch.Select(p => new Point2(
            ExperimentLayout.Px(context.Settings, corner.X + p.X), ExperimentLayout.Px(context.Settings, corner.Y + p.Y))).ToList();
        PenWork pen = new() { Name = "Fill", Detail = "Fill", Power = context.Values.One("power"), Speed = context.Values.One("speed") };
        pen.Fills.Add(new FillRegion(
            [ExperimentShapes.Rectangle(context.Settings, corner.X, corner.Y, SquareMm, SquareMm), hole], EvenOdd: true));
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), [pen], [], allowMove: false,
            options: new JobOptions { BottomUp = step == 2 });
    }
}
