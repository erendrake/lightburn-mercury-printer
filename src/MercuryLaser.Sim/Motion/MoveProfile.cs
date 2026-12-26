namespace MercuryLaser.Sim.Motion;

/// <summary>
/// One straight move: speed up evenly, hold, slow down evenly. A move too short to reach full
/// speed only speeds up and slows down.
/// </summary>
/// <param name="Length">How far, in millimetres.</param>
/// <param name="TopSpeed">Millimetres per second.</param>
/// <param name="Acceleration">Millimetres per second, per second.</param>
/// <param name="StartSpeed">The speed the head comes in with. Not above <paramref name="TopSpeed"/>.</param>
/// <param name="EndSpeed">The speed it leaves with. The length must allow it.</param>
public sealed record MoveProfile(double Length, double TopSpeed, double Acceleration, double StartSpeed = 0, double EndSpeed = 0)
{
    /// <summary>The fastest the head gets.</summary>
    public double PeakSpeed => Math.Max(Math.Max(StartSpeed, EndSpeed),
        Math.Min(TopSpeed, Math.Sqrt(Acceleration * Length + (StartSpeed * StartSpeed + EndSpeed * EndSpeed) / 2)));

    private double UpLength => (PeakSpeed * PeakSpeed - StartSpeed * StartSpeed) / (2 * Acceleration);
    private double DownLength => (PeakSpeed * PeakSpeed - EndSpeed * EndSpeed) / (2 * Acceleration);
    private double UpSeconds => (PeakSpeed - StartSpeed) / Acceleration;
    private double DownSeconds => (PeakSpeed - EndSpeed) / Acceleration;
    private double HoldSeconds => Math.Max(0, Length - UpLength - DownLength) / PeakSpeed;

    public double Seconds => UpSeconds + HoldSeconds + DownSeconds;

    /// <summary>How far along the move the head is after this many seconds.</summary>
    public double DistanceAt(double seconds)
    {
        if (seconds <= 0) return 0;
        if (seconds >= Seconds) return Length;
        if (seconds < UpSeconds) return StartSpeed * seconds + Acceleration * seconds * seconds / 2;
        double left = Seconds - seconds;
        if (left < DownSeconds) return Length - EndSpeed * left - Acceleration * left * left / 2;
        return UpLength + (seconds - UpSeconds) * PeakSpeed;
    }

    /// <summary>When the head has gone this far. The other way round from <see cref="DistanceAt"/>.</summary>
    public double SecondsAt(double distance)
    {
        if (distance <= 0) return 0;
        if (distance >= Length) return Seconds;
        if (distance < UpLength) return (SpeedAt(distance) - StartSpeed) / Acceleration;
        if (Length - distance < DownLength) return Seconds - (SpeedAt(distance) - EndSpeed) / Acceleration;
        return UpSeconds + (distance - UpLength) / PeakSpeed;
    }

    /// <summary>How fast the head is going at a place along the move.</summary>
    public double SpeedAt(double distance)
    {
        double left = Length - distance;
        if (distance < UpLength) return Math.Sqrt(StartSpeed * StartSpeed + 2 * Acceleration * Math.Max(0, distance));
        return left < DownLength ? Math.Sqrt(EndSpeed * EndSpeed + 2 * Acceleration * Math.Max(0, left)) : PeakSpeed;
    }
}
