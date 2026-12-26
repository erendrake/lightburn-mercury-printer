namespace MercuryLaser.Sim.Laser;

/// <summary>What the simulated laser is doing.</summary>
public enum LaserState
{
    Off,

    /// <summary>Stopped. The only state in which most keys work.</summary>
    Ready,

    /// <summary>Single file mode after START: the next job runs as soon as it arrives.</summary>
    Listening,

    Running,
}
