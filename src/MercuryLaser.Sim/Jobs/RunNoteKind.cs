namespace MercuryLaser.Sim.Jobs;

/// <summary>What sort of thing a <see cref="RunNote"/> says.</summary>
public enum RunNoteKind
{
    /// <summary>What happened. Nothing to check.</summary>
    Info,

    /// <summary>The simulator had to guess here: the real laser may do something else.</summary>
    Guess,

    /// <summary>The job is malformed, or asks for something the laser cannot do.</summary>
    Problem,
}
