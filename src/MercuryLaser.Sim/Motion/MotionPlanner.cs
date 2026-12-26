using MercuryLaser.Machine;

namespace MercuryLaser.Sim.Motion;

/// <summary>
/// Works out how long each move takes. Nobody has timed the real laser, so the times are an
/// estimate from two numbers in the old driver's settings: top speed (1067 mm/s) and
/// acceleration.
/// </summary>
public static class MotionPlanner
{
    /// <summary>
    /// The driver's run-up formula is v x v / (3 x 19600) mm, which is the distance needed to
    /// reach v at 3 g. It is for engraving sweeps; using it for lines and travel is our choice.
    /// </summary>
    public const double Acceleration = 3 * 9800;

    /// <summary>Lines that turn by less than this carry on at speed. Sharper corners stop the head. Our choice.</summary>
    private const double StopAngleDegrees = 30;

    private static readonly double CarryOnCosine = Math.Cos(StopAngleDegrees * Math.PI / 180);

    /// <summary>The same moves with their times. Moves of no length are left out.</summary>
    public static List<MotionStep> Schedule(IEnumerable<MotionStep> moves)
    {
        List<MotionStep> steps = moves.Where(move => move.Length > 0).ToList();
        double clock = 0;
        for (int first = 0; first < steps.Count;)
        {
            int next = first + 1;
            double length = steps[first].Length;
            while (next < steps.Count && CarriesOn(steps[next - 1], steps[next])) length += steps[next++].Length;

            MoveProfile profile = new(length, SpeedOf(steps[first]), Acceleration);
            double offset = 0;
            for (int i = first; i < next; i++)
            {
                MotionStep step = steps[i];
                double end = offset + step.Length;
                steps[i] = step with
                {
                    Profile = profile,
                    ProfileStart = clock,
                    ProfileOffset = offset,
                    StartSeconds = clock + profile.SecondsAt(offset),
                    EndSeconds = clock + (i == next - 1 ? profile.Seconds : profile.SecondsAt(end)),
                };
                offset = end;
            }
            clock += profile.Seconds;
            first = next;
        }
        return steps;
    }

    /// <summary>Travel is taken to be at full speed. How fast the real laser travels is not known.</summary>
    private static double SpeedOf(MotionStep step) => step.Kind == MotionKind.Travel
        ? MercuryMachine.TopSpeedMmPerSecond
        : Math.Max(0.1, step.SpeedPercent) / 100 * MercuryMachine.TopSpeedMmPerSecond;

    private static bool CarriesOn(MotionStep before, MotionStep after)
    {
        if (before.Kind != MotionKind.Cut || after.Kind != MotionKind.Cut) return false;
        if (before.Pen != after.Pen || !ReferenceEquals(before.Places, after.Places)) return false;
        double dot = (before.To.X - before.From.X) * (after.To.X - after.From.X) +
                     (before.To.Y - before.From.Y) * (after.To.Y - after.From.Y);
        return dot >= CarryOnCosine * before.Length * after.Length;
    }
}
