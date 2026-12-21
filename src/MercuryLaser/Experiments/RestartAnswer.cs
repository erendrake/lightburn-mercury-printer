namespace MercuryLaser.Experiments;

/// <summary>Whether the laser was switched off and on just before a step. Settings can carry over between jobs, so this changes what a result means.</summary>
public enum RestartAnswer
{
    /// <summary>The question was left blank.</summary>
    NotAnswered,

    /// <summary>It was.</summary>
    Yes,

    /// <summary>It was not.</summary>
    No,

    /// <summary>Nobody remembers.</summary>
    NotSure,
}
