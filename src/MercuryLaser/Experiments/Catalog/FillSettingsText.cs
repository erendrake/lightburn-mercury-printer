namespace MercuryLaser.Experiments.Catalog;

/// <summary>Setup lines the wood experiments (13 to 17) share, so every step reads the same way.</summary>
internal static class FillSettingsText
{
    /// <summary>
    /// The setup for a step that sends one job to a fresh piece of wood: put it down, number it,
    /// and, for a timed step, have a timer ready. The window adds the send line after it. Steps
    /// after the first ask for a new piece so no step burns over another.
    /// </summary>
    /// <param name="number">The step number, counted from 1.</param>
    /// <param name="timed">True to add a timer line, last, just before the window's send line.</param>
    /// <param name="untried">True to add the warning for a form that has not run on the laser yet, before the job is sent.</param>
    public static IReadOnlyList<string> SetUp(int number, bool timed, bool untried = false)
    {
        List<string> lines =
        [
            number == 1
                ? "Put a piece of wood on the table at the front left, flat and held down."
                : "Put a new piece of wood on the table at the front left, flat and held down. Do not reuse an earlier piece.",
            $"With a pencil, write \"{number}\" on the wood in the back right corner, well away from where the laser will work.",
        ];
        if (untried) lines.Insert(2, UntriedText);
        if (timed) lines.Add("Have a timer ready. Start it when the head starts moving.");
        return lines;
    }

    /// <summary>The warning for a step whose job form has never run on the laser.</summary>
    public const string UntriedText = "This has not been tried on the laser before, so stay close. If anything looks wrong, press Stop on the laser and tell Chris.";

    /// <summary>The material line shared by the wood experiments.</summary>
    public const string Wood = "A piece of plain wood, flat and held down, bigger than the picture of the job";

    /// <summary>What to do when the wood burns.</summary>
    public static readonly IReadOnlyList<string> IfFire = ["If the wood catches fire, press Stop on the laser and tell Chris."];
}
