using MercuryLaser.Configuration;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments;

/// <summary>Where experiment jobs sit on the table.</summary>
public static class ExperimentLayout
{
    /// <summary>How far in from the left edge the work starts.</summary>
    public const double LeftMm = 30;

    /// <summary>How far back from the front edge the work starts.</summary>
    public const double FrontMarginMm = 20;

    /// <summary>The top-left corner, in mm, of a job near the front left of the bed in use.</summary>
    public static Point2 FrontLeftMm(LaserSettings settings, double widthMm, double heightMm)
    {
        double bedDepthMm = Math.Min(settings.WorkspaceHeightMm, MercuryMachine.TableYmm);
        return new Point2(LeftMm, bedDepthMm - FrontMarginMm - heightMm);
    }

    /// <summary>Millimetres as page pixels at the job's DPI.</summary>
    public static double Px(LaserSettings settings, double mm) => Length.Pixels(mm, settings.Dpi);
}
