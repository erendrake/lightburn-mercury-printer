namespace MercuryLaser.Experiments.Catalog;

/// <summary>Lines the only-when-Chris-asks experiments (18 to 22 and 24) share, so they read the same way.</summary>
internal static class ChrisAsksText
{
    /// <summary>The first setup line of each of these experiments.</summary>
    public const string OnlyWhenAsked = "Only do this when Chris asks you to.";

    /// <summary>
    /// The warning for a step whose job form has never run on the laser. The same words as the
    /// fill experiments' warning, so dad sees one sentence for one meaning.
    /// </summary>
    public const string Untried = "This has not been tried on the laser before, so stay close. If anything looks wrong, press Stop on the laser and tell Chris.";

    /// <summary>
    /// For a step that is sent but not started. The window adds its own line about pressing
    /// Start after every sending step; this one tells dad that this time is different.
    /// </summary>
    public const string DoNotStart = "This time, do not press Start after sending.";

    /// <summary>The material line for the cardboard experiments.</summary>
    public const string Cardboard = "A piece of cardboard, flat and held down";

    /// <summary>What to do when the panel complains.</summary>
    public const string PanelError = "If the panel shows an error, switch the laser off and on, then tell Chris.";

    /// <summary>What to do when the cardboard burns.</summary>
    public const string CardboardFire = "If the cardboard smokes a lot or catches fire, press Stop on the laser and tell Chris.";

    /// <summary>The pencil number that tells the pieces apart afterwards.</summary>
    public static string Number(int number, string material) =>
        $"With a pencil, write \"{number}\" on the {material} in the back right corner, well away from where the laser will work.";
}
