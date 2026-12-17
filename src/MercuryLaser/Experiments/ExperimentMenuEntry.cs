namespace MercuryLaser.Experiments;

/// <summary>One line of the experiments list: a group heading, or an experiment to pick.</summary>
/// <param name="Text">What the line says.</param>
/// <param name="Experiment">The experiment, or null for a heading.</param>
public sealed record ExperimentMenuEntry(string Text, Experiment? Experiment)
{
    /// <summary>True for a group heading, which cannot be picked.</summary>
    public bool IsHeading => Experiment is null;
}
