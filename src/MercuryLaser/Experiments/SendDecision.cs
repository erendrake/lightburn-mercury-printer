namespace MercuryLaser.Experiments;

/// <summary>The answer to "may this step's job be sent now?".</summary>
/// <param name="Kind">Send, refuse or ask.</param>
/// <param name="Message">Why it is refused, or the question to ask. Empty for a plain send.</param>
public sealed record SendDecision(SendDecisionKind Kind, string Message);
