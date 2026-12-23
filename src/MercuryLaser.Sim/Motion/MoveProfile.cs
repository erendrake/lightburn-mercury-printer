namespace MercuryLaser.Sim.Motion;

/// <summary>
/// A move that starts and ends at rest: speed up evenly, hold, slow down evenly. A move too
/// short to reach full speed only speeds up and slows down.
/// </summary>
/// <param name="Length">How far, in millimetres.</param>
/// <param name="TopSpeed">Millimetres per second.</param>
/// <param name="Acceleration">Millimetres per second, per second.</param>
public sealed record MoveProfile(double Length, double TopSpeed, double Acceleration)
{
    private double RampLength => Math.Min(Length / 2, TopSpeed * TopSpeed / (2 * Acceleration));
    private double RampSeconds => Math.Sqrt(2 * RampLength / Acceleration);
    private double HoldSeconds => (Length - 2 * RampLength) / TopSpeed;

    public double Seconds => 2 * RampSeconds + HoldSeconds;

    /// <summary>How far along the move the head is after this many seconds.</summary>
    public double DistanceAt(double seconds)
    {
        if (seconds <= 0) return 0;
        if (seconds >= Seconds) return Length;
        if (seconds < RampSeconds) return Acceleration * seconds * seconds / 2;
        double left = Seconds - seconds;
        if (left < RampSeconds) return Length - Acceleration * left * left / 2;
        return RampLength + (seconds - RampSeconds) * TopSpeed;
    }

    /// <summary>When the head has gone this far. The other way round from <see cref="DistanceAt"/>.</summary>
    public double SecondsAt(double distance)
    {
        if (distance <= 0) return 0;
        if (distance >= Length) return Seconds;
        if (distance < RampLength) return Math.Sqrt(2 * distance / Acceleration);
        double left = Length - distance;
        if (left < RampLength) return Seconds - Math.Sqrt(2 * left / Acceleration);
        return RampSeconds + (distance - RampLength) / TopSpeed;
    }
}
