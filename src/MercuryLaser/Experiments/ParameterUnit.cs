namespace MercuryLaser.Experiments;

/// <summary>What an <see cref="ExperimentParameter"/> value measures.</summary>
public enum ParameterUnit
{
    /// <summary>Laser power, in percent.</summary>
    Power,

    /// <summary>Speed, in percent.</summary>
    Speed,

    /// <summary>A length in millimetres.</summary>
    Millimetres,

    /// <summary>Dots per inch.</summary>
    Dpi,

    /// <summary>A plain number.</summary>
    Count,

    /// <summary>An angle in degrees.</summary>
    Degrees,
}
