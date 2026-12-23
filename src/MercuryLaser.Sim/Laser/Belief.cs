namespace MercuryLaser.Sim.Laser;

/// <summary>One of the <see cref="LaserBeliefs"/>, described for the window's list.</summary>
/// <param name="Title">What is believed, as a sentence that is true when switched on.</param>
/// <param name="Evidence">How sure we are, and which experiment settles it.</param>
/// <param name="IsOn">Reads it.</param>
/// <param name="Set">The same beliefs with this one switched.</param>
public sealed record Belief(string Title, string Evidence, Func<LaserBeliefs, bool> IsOn, Func<LaserBeliefs, bool, LaserBeliefs> Set)
{
    /// <summary>Every belief that can be switched.</summary>
    public static IReadOnlyList<Belief> All { get; } =
    [
        new("Settings carry on from the last job's place",
            "Likely: a job with 17 settings on 2026-12-19 left the next job one place late, until a restart.",
            beliefs => beliefs.PlacesCarryOver, (beliefs, on) => beliefs with { PlacesCarryOver = on }),
        new("Power 0 keeps the place's old power",
            "Likely. Power 0 did burn on 2026-12-21 (experiment 3), about as dark as the line before it. Off: power 0 burns nothing.",
            beliefs => beliefs.ZeroPowerKeepsLast, (beliefs, on) => beliefs with { ZeroPowerKeepsLast = on }),
        new("New settings partway reach waiting work",
            "Likely. On 2026-12-21 the last 10 of every 16 squares burned with the settings sent after them (experiment 27 version 1).",
            beliefs => beliefs.ReadsAhead, (beliefs, on) => beliefs with { ReadsAhead = on }),
        new("3D shades are a share of the pen's power",
            "Likely not: on 2026-12-21 the same shades burned about as dark at pen power 50 as at 100.",
            beliefs => beliefs.GrayIsShareOfPen, (beliefs, on) => beliefs with { GrayIsShareOfPen = on }),
        new("The head goes home before each job",
            "Open. Only matters for a job that starts where the head is. Experiment 18 settles it.",
            beliefs => beliefs.HomesFirst, (beliefs, on) => beliefs with { HomesFirst = on }),
        new("A panel change replaces every pen's setting",
            "Open. On 2026-12-23 the panel showed 65.0% and 40% for a job that was not sent with either, as far as we know.",
            beliefs => beliefs.PanelChangesEveryPen, (beliefs, on) => beliefs with { PanelChangesEveryPen = on }),
        new("A panel change stays for later jobs",
            "Open. If it does, one press of SPEED can spoil the experiments after it.",
            beliefs => beliefs.PanelChangeStays, (beliefs, on) => beliefs with { PanelChangeStays = on }),
        new("The screen shows the first pen a job uses",
            "Open. Every job seen on the real screen with its settings known had one speed for all pens. Off: it shows pen 1.",
            beliefs => beliefs.ScreenShowsFirstPenUsed, (beliefs, on) => beliefs with { ScreenShowsFirstPenUsed = on }),
    ];
}
