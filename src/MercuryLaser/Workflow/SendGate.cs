namespace MercuryLaser.Workflow;

/// <summary>
/// Whether the Send button may be used, and whether the window may load another drawing
/// meanwhile. Holds every reason in one place, so no part of the window can forget one.
/// </summary>
public sealed class SendGate
{
    /// <summary>A file is loaded and converted without trouble.</summary>
    public bool JobReady { get; set; }

    /// <summary>What is missing from the settings before anything can be sent, or null.</summary>
    public string? NotReadyStatus { get; set; }

    /// <summary>Why nothing may be sent right now (several LightBurn windows), or null.</summary>
    public string? BlockReason { get; set; }

    /// <summary>Send was clicked and it is not settled yet whether the job goes: a question may be on screen.</summary>
    public bool Deciding { get; internal set; }

    /// <summary>A job is on its way to the laser.</summary>
    public bool Sending { get; set; }

    public bool CanSend => JobReady && !Busy && BlockReason is null && NotReadyStatus is null;

    /// <summary>
    /// From the click on Send until the job has gone. The drawing on screen must not change
    /// in that time, or the window would show one job while another goes to the laser.
    /// </summary>
    public bool Busy => Deciding || Sending;
}
