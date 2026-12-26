using MercuryLaser.Geometry;

namespace MercuryLaser.Sim.Motion;

/// <summary>
/// Works out how long each move takes, with the numbers found in GCC's firmware 2.28
/// (docs/simulator.md, "What firmware 2.28 told us"). Dad's laser runs 1.42 and has not been timed.
/// </summary>
public static class MotionPlanner
{
    /// <summary>3 g, for everything in the engraving part of a job. The old driver's run-up formula has the same number.</summary>
    public const double EngravingAcceleration = 29440;

    /// <summary>0.1 g, for lines and for travel between them. So a short line never gets near a high speed.</summary>
    public const double LineAcceleration = 981;

    /// <summary>The head starts and stops at this speed, not from nothing.</summary>
    public const double CrawlSpeed = 15.625;

    /// <summary>Lines that turn by more than this stop the head.</summary>
    private const double StopAngleDegrees = 30;

    /// <summary>Travel between lines goes at speed 50%.</summary>
    private const int TravelSpeedTenths = 500;

    /// <summary>Below speed 3% engraving goes no slower, and lines go at about half the speed asked for.</summary>
    public const int SlowestEngravingTenths = 30;
    private const double SlowLineMmPerSecondPerTenth = 0.527;

    // How long the head stands still at the end of a move that stops.
    private const double RowDwell = 0.032;
    private const double CornerDwell = 0.0016;
    private const double SlightTurnDwell = 0.0096;
    private const double SlightTurnDegrees = 60;

    /// <summary>The same moves with their times. Moves of no length are left out.</summary>
    /// <param name="startSeconds">When the first one starts.</param>
    public static List<MotionStep> Schedule(IEnumerable<MotionStep> moves, double startSeconds = 0)
    {
        List<MotionStep> steps = moves.Where(move => move.Length > 0).ToList();
        double clock = startSeconds, enter = 0;
        for (int i = 0; i < steps.Count; i++)
        {
            MotionStep step = steps[i];
            MotionStep? next = i + 1 < steps.Count ? steps[i + 1] : null;
            double top = SpeedOf(step), rest = Math.Min(CrawlSpeed, top);
            double acceleration = step.InEngraving ? EngravingAcceleration : LineAcceleration;
            enter = Math.Max(enter, rest);

            bool carriesOn = next is not null && CarriesOn(step, next);
            double exit = rest;
            if (carriesOn)
            {
                double reachable = Math.Sqrt(enter * enter + 2 * acceleration * step.Length);
                exit = Math.Max(rest, Math.Min(Math.Min(top, reachable), TurnSpeed(step, next!, top)));
            }
            MoveProfile profile = new(step.Length, top, acceleration, enter, exit);
            double end = clock + profile.Seconds + (carriesOn ? 0 : Dwell(step, next));
            steps[i] = step with { Profile = profile, StartSeconds = clock, EndSeconds = end };
            clock = end;
            enter = carriesOn ? exit : 0;
        }
        return steps;
    }

    /// <summary>The speed a pen setting really stands for, in millimetres per second. Close to 10.67 a percent, but not on it.</summary>
    /// <param name="tenths">The speed as sent, in 0.1%.</param>
    public static double RealSpeed(int tenths, bool engraving)
    {
        if (!engraving && tenths < SlowestEngravingTenths) return Math.Max(1, tenths) * SlowLineMmPerSecondPerTenth;

        // The firmware's own whole-number arithmetic: how many times it adds the acceleration
        // before it stops speeding up. One unit is 3.90625 mm/s.
        tenths = Math.Max(SlowestEngravingTenths, tenths);
        int perTick = (engraving ? 30 : 1) * 13173 >> 4;
        int asked = tenths * 10800 / 1000 * 8 - 2540;
        int doubled = asked >= 82805 ? (17368139 / perTick) >> 2 : ((asked >> 2) * 839 / perTick) >> 2;
        return (4 + (doubled >> 1) * (perTick * 8 / 65536.0)) * 3.90625;
    }

    private static double SpeedOf(MotionStep step) => step.Kind == MotionKind.Travel && !step.InEngraving
        ? RealSpeed(TravelSpeedTenths, engraving: false)
        : RealSpeed(step.Places[step.Pen].SpeedTenths, step.InEngraving);

    private static bool CarriesOn(MotionStep before, MotionStep after) =>
        before.Kind == MotionKind.Cut && after.Kind == MotionKind.Cut &&
        before.Pen == after.Pen && before.Places[before.Pen] == after.Places[after.Pen] &&
        Turn(before, after) <= StopAngleDegrees;

    /// <summary>
    /// How fast the head may go from one line into the next: slower for a sharper turn, and no faster than
    /// it can brake within the next line alone. So curves made of short pieces are slow.
    /// </summary>
    private static double TurnSpeed(MotionStep before, MotionStep after, double top)
    {
        double angle = Math.Floor(Turn(before, after) + 0.5);
        double turning = angle < 1 ? top : CrawlSpeed + 293 / angle;
        return Math.Min(turning, Math.Sqrt(CrawlSpeed * CrawlSpeed + 2 * LineAcceleration * after.Length));
    }

    private static double Dwell(MotionStep step, MotionStep? next)
    {
        if (step.InEngraving) return RowDwell;
        return next is not null && Turn(step, next) < SlightTurnDegrees ? SlightTurnDwell : CornerDwell;
    }

    /// <summary>The change of direction between two moves, 0 to 180 degrees.</summary>
    private static double Turn(MotionStep before, MotionStep after)
    {
        Point2 a = new(before.To.X - before.From.X, before.To.Y - before.From.Y);
        Point2 b = new(after.To.X - after.From.X, after.To.Y - after.From.Y);
        return Math.Abs(Math.Atan2(a.X * b.Y - a.Y * b.X, a.X * b.X + a.Y * b.Y)) * 180 / Math.PI;
    }
}
