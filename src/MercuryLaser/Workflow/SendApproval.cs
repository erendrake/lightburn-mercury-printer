namespace MercuryLaser.Workflow;

/// <summary>What came of a click on Send.</summary>
/// <param name="Job">The job to send now, or null when nothing is to be sent.</param>
/// <param name="WhyNot">What to tell the person when that needs saying. Null when they said no themselves, or it is on screen already.</param>
public sealed record SendApproval(PreparedJob? Job, string? WhyNot = null)
{
    /// <summary>Nothing is to be sent, and there is nothing to add.</summary>
    public static readonly SendApproval No = new((PreparedJob?)null);
}
