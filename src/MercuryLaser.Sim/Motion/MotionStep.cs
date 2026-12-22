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
/// <param name="AirAsked">Whether the job asks for air with this pen (the RS mask). Only means anything while engraving.</param>
/// <param name="Row">What is burned, for an engraving sweep.</param>
public sealed record MotionStep(MotionKind Kind, Point2 From, Point2 To, SettingPlaces Places, int Pen, bool AirAsked, EngravedRow? Row = null)
{
    public double Length { get; } = Math.Sqrt((To.X - From.X) * (To.X - From.X) + (To.Y - From.Y) * (To.Y - From.Y));

    // ---- filled in by MotionPlanner ----

    /// <summary>When this move starts, in seconds from Start.</summary>
    public double StartSeconds { get; init; }
    public double EndSeconds { get; init; }

    /// <summary>The speed curve. Lines that carry on without a sharp corner share one.</summary>
    public MoveProfile? Profile { get; init; }

    /// <summary>When <see cref="Profile"/> starts, and how far along it this move begins.</summary>
    public double ProfileStart { get; init; }
    public double ProfileOffset { get; init; }

    public double SpeedPercent => Places[Pen].SpeedTenths / 10.0;
    public int PowerPercent => Places[Pen].PowerPercent;

    /// <summary>How far along this move the head is, in millimetres.</summary>
    public double DistanceAt(double seconds)
    {
        if (seconds >= EndSeconds) return Length;
        if (Profile is null || seconds <= StartSeconds) return 0;
        return Math.Clamp(Profile.DistanceAt(seconds - ProfileStart) - ProfileOffset, 0, Length);
    }

    public Point2 PointAt(double distance)
    {
        double part = Length == 0 ? 1 : distance / Length;
        return new Point2(From.X + (To.X - From.X) * part, From.Y + (To.Y - From.Y) * part);
    }
}
