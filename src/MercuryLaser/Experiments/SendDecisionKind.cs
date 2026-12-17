namespace MercuryLaser.Experiments;

/// <summary>What the Experiments window does when Send is clicked.</summary>
public enum SendDecisionKind
{
    /// <summary>Send it.</summary>
    Send,

    /// <summary>Do not send; show the message as the status.</summary>
    Refuse,

    /// <summary>Ask the message as a yes-or-no question first, and send only on Yes.</summary>
    Ask,
}
