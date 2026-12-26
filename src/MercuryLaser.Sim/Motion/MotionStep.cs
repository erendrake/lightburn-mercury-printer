using MercuryLaser.Geometry;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;

namespace MercuryLaser.Sim.Motion;

/// <summary>
/// One straight move of the head. Positions are millimetres on the table: 0, 0 is the home
/// corner (back left), x to the right, y toward the front.
/// </summary>
/// <param name="Places">The 16 setting places as they are during this move.</param>
/// <param name="Pen">Which place is selected, 1 to 16.</param>
/// <param name="RampAsked">Whether the job's RS mask has this pen on. In firmware 2.28 that makes the power follow the head's speed in lines.</param>
/// <param name="Row">What is burned, for an engraving sweep.</param>
public sealed record MotionStep(MotionKind Kind, Point2 From, Point2 To, SettingPlaces Places, int Pen, bool RampAsked, EngravedRow? Row = null)
{
    public double Length { get; } = Math.Sqrt((To.X - From.X) * (To.X - From.X) + (To.Y - From.Y) * (To.Y - From.Y));

    /// <summary>True in the engraving part of a job, for its rows and for the moves between them.</summary>
    public bool InEngraving { get; init; }

    // ---- filled in by MotionPlanner ----

    /// <summary>When this move starts, in seconds from Start.</summary>
    public double StartSeconds { get; init; }

    /// <summary>When the next move starts. The head may stand still for a moment before that.</summary>
    public double EndSeconds { get; init; }

    /// <summary>The speed curve.</summary>
    public MoveProfile? Profile { get; init; }

    public double SpeedPercent => Places[Pen].SpeedTenths / 10.0;
    public int PowerPercent => Places[Pen].PowerPercent;

    /// <summary>How far along this move the head is, in millimetres.</summary>
    public double DistanceAt(double seconds)
    {
        if (seconds >= EndSeconds) return Length;
        if (Profile is null || seconds <= StartSeconds) return 0;
        return Profile.DistanceAt(seconds - StartSeconds);
    }

    public Point2 PointAt(double distance)
    {
        double part = Length == 0 ? 1 : distance / Length;
        return new Point2(From.X + (To.X - From.X) * part, From.Y + (To.Y - From.Y) * part);
    }
}
