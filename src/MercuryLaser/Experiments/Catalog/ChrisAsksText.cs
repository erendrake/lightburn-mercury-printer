namespace MercuryLaser.Experiments.Catalog;

/// <summary>Lines the only-when-Chris-asks experiments (9, 10, 18, 19, 21, 22 and 26 to 29) share, so they read the same way.</summary>
internal static class ChrisAsksText
{
    /// <summary>The first setup line of each of these experiments.</summary>
    public const string OnlyWhenAsked = "Only do this when Chris asks you to.";

    /// <summary>The first setup line of a step that waits until Chris has said to go ahead.</summary>
    public const string WaitForChris = "Wait until Chris says to go ahead. Do not run this before then.";

    /// <summary>
    /// The restart that puts the laser's 16 settings back in place, for a step whose answer
    /// would be spoiled if an earlier job had left them one off (experiment 20's lesson).
    /// </summary>
    public const string Restart = "Switch the laser off, wait 30 seconds, and switch it back on. Wait until it is ready.";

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
