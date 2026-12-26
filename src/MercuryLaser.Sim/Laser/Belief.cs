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
            "Likely: a job with 17 settings on 2026-12-19 left the next job one place late, until a restart. Firmware 2.28 does the same.",
            beliefs => beliefs.PlacesCarryOver, (beliefs, on) => beliefs with { PlacesCarryOver = on }),
        new("Power 0 keeps the place's old power",
            "Power 0 did burn on 2026-12-21 (experiment 3), about as dark as the line before it. Firmware 2.28 does not explain it: there power 0 is about 0.5%. Off: power 0 burns nothing.",
            beliefs => beliefs.ZeroPowerKeepsLast, (beliefs, on) => beliefs with { ZeroPowerKeepsLast = on }),
        new("New settings partway reach waiting work",
            "Likely. On 2026-12-21 the last 10 of every 16 squares burned with the settings sent after them. Firmware 2.28's queues give 8 to 11.",
            beliefs => beliefs.ReadsAhead, (beliefs, on) => beliefs with { ReadsAhead = on }),
        new("The power ramp works in lines",
            "Open. Firmware 2.28 and the manual have it, but it would make fast short lines much weaker, and on 2026-12-22 they came out a little darker.",
            beliefs => beliefs.PowerFollowsSpeed, (beliefs, on) => beliefs with { PowerFollowsSpeed = on }),
        new("Lines right after engraving run at 50%",
            "From firmware 2.28, when no pen is selected in between. Never tried on the real laser.",
            beliefs => beliefs.EngravingEndResetsSpeed, (beliefs, on) => beliefs with { EngravingEndResetsSpeed = on }),
        new("The laser can draw circles and arcs",
            "From firmware 2.28. Experiment 22 settles it for the real one.",
            beliefs => beliefs.KnowsShapes, (beliefs, on) => beliefs with { KnowsShapes = on }),
        new("3D shades are a share of the pen's power",
            "Likely not: on 2026-12-21 the same shades burned about as dark at pen power 50 as at 100, and firmware 2.28 ignores the pen there.",
            beliefs => beliefs.GrayIsShareOfPen, (beliefs, on) => beliefs with { GrayIsShareOfPen = on }),
        new("The head goes home before each job",
            "Likely not: firmware 2.28 goes home only when switched on. Only matters for a job that starts where the head is (experiment 18).",
            beliefs => beliefs.HomesFirst, (beliefs, on) => beliefs with { HomesFirst = on }),
        new("Power set during a pause counts double",
            "Open. Firmware 2.28 stores it doubled, so 50 or more would be full power. Looks like a mistake GCC may have made later than dad's 1.42.",
            beliefs => beliefs.PausedPowerDoubles, (beliefs, on) => beliefs with { PausedPowerDoubles = on }),
        new("A new job is the one Start runs",
            "Start right after sending has always run the job just sent. In firmware 2.28 the choice stays on the older job when there is one. Experiment 21.",
            beliefs => beliefs.NewJobIsSelected, (beliefs, on) => beliefs with { NewJobIsSelected = on }),
        new("The screen shows the first pen a job uses",
            "Likely not: firmware 2.28 shows the first setting in the job, which is pen 1's.",
            beliefs => beliefs.ScreenShowsFirstPenUsed, (beliefs, on) => beliefs with { ScreenShowsFirstPenUsed = on }),
    ];
}
