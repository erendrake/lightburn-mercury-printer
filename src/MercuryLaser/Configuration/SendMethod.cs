namespace MercuryLaser.Configuration;

/// <summary>How a job gets to the print server.</summary>
public enum SendMethod
{
    /// <summary>LPR, with a queue name. The usual way.</summary>
    Lpr,

    /// <summary>The bytes alone, to a port that prints whatever arrives.</summary>
    Raw,
}
