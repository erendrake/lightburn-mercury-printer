namespace MercuryLaser.Sim.Laser;

/// <summary>
/// What we think the laser does where nobody is sure. Each one can be switched in the
/// simulator's window to see what a job would do the other way. When a test settles one,
/// change its default here and its entry in <see cref="Belief.All"/>.
///
/// Where firmware 2.28 and a burn on the real laser disagree, the burn wins.
/// </summary>
public sealed record LaserBeliefs
{
    /// <summary>A job's settings go in after the last job's, not from place 1.</summary>
    public bool PlacesCarryOver { get; init; } = true;

    /// <summary>FS0 leaves the place's old power as it was, so "power 0" may still burn.</summary>
    public bool ZeroPowerKeepsLast { get; init; } = true;

    /// <summary>
    /// The laser reads ahead, so settings sent partway through a job also change work that is
    /// sent before them but not drawn yet.
    /// </summary>
    public bool ReadsAhead { get; init; } = true;

    /// <summary>In lines at speed 3% or more, the power drops when the head is slower than asked (the power ramp).</summary>
    public bool PowerFollowsSpeed { get; init; }

    /// <summary>The end of the engraving sets the speed to 50% until a pen is selected.</summary>
    public bool EngravingEndResetsSpeed { get; init; } = true;

    /// <summary>The laser draws circles, arcs, boxes and wedges by itself.</summary>
    public bool KnowsShapes { get; init; } = true;

    /// <summary>A 3D mode level is a share of the pen's power. False: of full power.</summary>
    public bool GrayIsShareOfPen { get; init; }

    /// <summary>The head goes home before a job, so a job that starts "where the head is" starts at home.</summary>
    public bool HomesFirst { get; init; }

    /// <summary>A power set during a pause burns at twice the number on the screen.</summary>
    public bool PausedPowerDoubles { get; init; }

    /// <summary>A job that arrives becomes the one Start runs. False: the choice stays on the older one.</summary>
    public bool NewJobIsSelected { get; init; } = true;

    /// <summary>The screen shows the first pen the job uses. False: pen 1.</summary>
    public bool ScreenShowsFirstPenUsed { get; init; }
}
