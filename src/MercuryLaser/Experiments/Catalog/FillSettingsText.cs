namespace MercuryLaser.Experiments.Catalog;

/// <summary>Setup lines the wood experiments (13 to 17) share, so every step reads the same way.</summary>
internal static class FillSettingsText
{
    /// <summary>
    /// The setup for a step that sends one job to a fresh piece of wood: put it down, number it,
    /// send, start. Steps after the first ask for a new piece so no step burns over another.
    /// </summary>
    /// <param name="number">The step number, counted from 1.</param>
    /// <param name="timed">True to add a timer line after Start.</param>
    public static IReadOnlyList<string> SetUp(int number, bool timed)
    {
        List<string> lines =
        [
            number == 1
                ? "Put a piece of wood on the table at the front left, flat and held down."
                : "Put a new piece of wood on the table at the front left, flat and held down. Do not reuse an earlier piece.",
            $"With a pencil, write \"{number}\" on the wood in the back right corner, well away from where the laser will work.",
            "Send the job and press Start on the laser.",
        ];
        if (timed) lines.Add("Start a timer when the head starts moving.");
        return lines;
    }

    /// <summary>The material line shared by the wood experiments.</summary>
    public const string Wood = "A piece of plain wood, flat and held down, bigger than the picture of the job";

    /// <summary>What to do when the wood burns.</summary>
    public static readonly IReadOnlyList<string> IfFire = ["If the wood catches fire, press Stop on the laser and tell Chris."];
}
