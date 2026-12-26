using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments;

/// <summary>Where experiment jobs sit on the table: close to the corner, because dad lines the wood up with it and the strip in between is wasted.</summary>
public static class ExperimentLayout
{
    /// <summary>How far in from the left edge the work starts.</summary>
    public const double LeftMm = 10;

    /// <summary>How far back from the front edge the work starts.</summary>
    public const double FrontMarginMm = 10;

    /// <summary>
    /// The top-left corner, in mm, of a job near the front left of the bed in use, or where dad
    /// dragged it (<see cref="ExperimentContext.MoveMm"/>). A move is cut short at the edge of the bed,
    /// because the steps of one experiment are not all the same size.
    /// </summary>
    public static Point2 FrontLeftMm(ExperimentContext context, double widthMm, double heightMm)
    {
        double bedWidthMm = Math.Min(context.Settings.WorkspaceWidthMm, MercuryMachine.TableXmm);
        double bedDepthMm = Math.Min(context.Settings.WorkspaceHeightMm, MercuryMachine.TableYmm);
        return new Point2(
            Moved(LeftMm, context.MoveMm.X, bedWidthMm - widthMm),
            Moved(bedDepthMm - FrontMarginMm - heightMm, context.MoveMm.Y, bedDepthMm - heightMm));
    }

    /// <summary>Work that was not moved stays exactly where it was, so work too big for the bed is still refused.</summary>
    private static double Moved(double start, double move, double furthest) =>
        move == 0 ? start : Math.Max(0, Math.Min(start + move, furthest));

    /// <summary>
    /// How far a step's job really is from its usual place. Less than <see cref="ExperimentContext.MoveMm"/>
    /// when the edge of the bed cut the move short.
    /// </summary>
    public static Point2 MovedBy(ExperimentStep step, ExperimentContext context, LaserJob job)
    {
        LaserJob usual = step.BuildJob(context with { MoveMm = new Point2(0, 0) });
        if (WorkBox.Of(job) is not WorkBox now || WorkBox.Of(usual) is not WorkBox home) return context.MoveMm;
        return new Point2(now.LeftMm - home.LeftMm, now.TopMm - home.TopMm);
    }

    /// <summary>Millimetres as page pixels at the job's DPI.</summary>
    public static double Px(LaserSettings settings, double mm) => Length.Pixels(mm, settings.Dpi);
}
