namespace MercuryLaser.Sim.Jobs;

/// <summary>One line for the simulator's log.</summary>
public sealed record RunNote(RunNoteKind Kind, string Text);
