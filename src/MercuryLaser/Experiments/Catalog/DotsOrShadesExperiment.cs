using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Imaging;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 28: one built-in picture engraved twice on the same wood, as shades (3D mode) and as dots.</summary>
public static class DotsOrShadesExperiment
{
    private const double GapMm = 3;

    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        28, ExperimentGroup.OnlyWhenChrisAsks, "The same picture as shades and as dots",
        "Dad's engravings have shown that Grayscale works. This compares it with dots, which have no engraving on record. " +
        "The same built-in picture (a shaded ball, a strip from white to black, lines 2, 1, 0.5, 0.3 and 0.2 mm wide) goes on the same wood twice, " +
        "through the code LightBurn pictures use. Step 1 (front): Grayscale, 3D mode, white at power 0. " +
        "Step 2 (back, burned last because the air blows soot from front to back): Stucki dots, ordinary engraving. Two jobs, because a job is either 3D or not. " +
        "Look for: which has more separate shades in the strip, which looks rounder, and the finest lines still open. " +
        "Dots burn at full power wherever they burn, so they may need less power than shades; shadesPower and dotsPower are separate for that.",
        true,
        [
            new ExperimentParameter("shadesPower", "Power of black in the shades picture", ParameterUnit.Power, [40], 5, 100),
            new ExperimentParameter("dotsPower", "Power of every dot in the dots picture", ParameterUnit.Power, [40], 5, 100),
            new ExperimentParameter("speed", "Speed of both pictures", ParameterUnit.Speed, [50], 1, 90),
        ],
        [
            new ExperimentStep(
                "As shades",
                FillSettingsText.Wood,
                [
                    ChrisAsksText.OnlyWhenAsked,
                    "Put the wood on the table at the front left, flat and held down. It must stay exactly where it is for both steps.",
                ],
                [
                    "A ball, some lines and a strip that goes from light to dark are engraved.",
                    "Leave the wood where it is and go to the next step.",
                ],
                context => Build(context, 1),
                [ChrisAsksText.PanelError, .. FillSettingsText.IfFire],
                "Grayscale, 3D mode."),
            new ExperimentStep(
                "As dots",
                "The same piece of wood, not moved",
                ["Leave the wood exactly where it is."],
                [
                    "The same ball, lines and strip are engraved again, behind the first.",
                    "Tell Chris which one looks better, which ball looks rounder, and which one shows the finest lines. A photo of both together helps.",
                ],
                context => Build(context, 2),
                [ChrisAsksText.PanelError, .. FillSettingsText.IfFire],
                "Stucki dots, ordinary engraving.") { SamePiece = true },
        ])
    {
        Version = 2,
    };

    private static LaserJob Build(ExperimentContext context, int step)
    {
        LaserSettings settings = context.Settings;
        // Both steps place the whole test, so the two pictures line up.
        Point2 corner = ExperimentLayout.FrontLeftMm(context, TestPicture.WidthMm, 2 * TestPicture.DepthMm + GapMm);
        double topMm = step == 2 ? corner.Y : corner.Y + TestPicture.DepthMm + GapMm;
        double scale = ExperimentLayout.Px(settings, 1.0 / TestPicture.PixelsPerMm);
        Affine place = Affine.ScaleThenMove(scale, scale, ExperimentLayout.Px(settings, corner.X), ExperimentLayout.Px(settings, topMm));

        PenWork pen = new()
        {
            Name = step == 1 ? "Shades" : "Dots",
            Detail = "Image",
            Power = context.Values.One(step == 1 ? "shadesPower" : "dotsPower"),
            Speed = context.Values.One("speed"),
        };
        pen.Images.Add(new PlacedImage(TestPicture.Create(), place, step == 1 ? null : DitherMethod.Stucki));
        LaserJob job = JobBuilder.Build(settings, Self.Value.JobName(step, pen.Name), [pen], [], allowMove: false);
        return job with { WholeTest = new WorkBox(corner.X, corner.Y, TestPicture.WidthMm, 2 * TestPicture.DepthMm + GapMm) };
    }
}
