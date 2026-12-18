namespace MercuryLaser.Experiments;

/// <summary>The most power and speed an experiment may use, in percent.</summary>
public sealed record ExperimentLimits(double MaxPower = 100, double MaxSpeed = 90);
