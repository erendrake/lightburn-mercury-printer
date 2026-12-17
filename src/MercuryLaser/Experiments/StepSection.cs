namespace MercuryLaser.Experiments;

/// <summary>One part of a step as the window shows it, such as "Set up" and its lines.</summary>
/// <param name="Heading">The bold words before the lines. Empty for a line that stands alone.</param>
/// <param name="Lines">The lines under the heading.</param>
/// <param name="Numbered">True to number the lines 1, 2, 3; false to run them after the heading.</param>
public sealed record StepSection(string Heading, IReadOnlyList<string> Lines, bool Numbered);
