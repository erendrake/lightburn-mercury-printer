namespace MercuryLaser.LightBurn;

/// <summary>The job resolution chosen for a LightBurn file, and what to tell the person about it.</summary>
/// <param name="Dpi">One of the laser's resolutions.</param>
/// <param name="Description">One line on where the resolution came from. Goes in the report, not a warning.</param>
/// <param name="Warnings">Things the person should look at: a resolution the laser cannot do, layers that disagree.</param>
public sealed record ResolutionChoice(int Dpi, string Description, IReadOnlyList<string> Warnings);
