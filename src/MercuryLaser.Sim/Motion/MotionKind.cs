namespace MercuryLaser.Sim.Motion;

/// <summary>What the head is doing during a move.</summary>
public enum MotionKind
{
    /// <summary>Moving with the laser off.</summary>
    Travel,

    /// <summary>Sweeping along one row of engraving.</summary>
    Engrave,

    /// <summary>Following a line with the laser on.</summary>
    Cut,
}
