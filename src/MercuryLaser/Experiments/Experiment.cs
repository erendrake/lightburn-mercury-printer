namespace MercuryLaser.Experiments;

/// <summary>A numbered test run on the laser, made of steps.</summary>
/// <param name="Number">The experiment number.</param>
/// <param name="Group">The list section it appears under.</param>
/// <param name="Title">Its name, in dad's words.</param>
/// <param name="ForChris">Notes for Chris, where technical words are allowed.</param>
/// <param name="OnlyWhenChrisAsks">True when dad should not run it on his own.</param>
/// <param name="Parameters">The settings Chris may override.</param>
/// <param name="Steps">The steps, in order.</param>
public sealed record Experiment(
    int Number,
    ExperimentGroup Group,
    string Title,
    string ForChris,
    bool OnlyWhenChrisAsks,
    IReadOnlyList<ExperimentParameter> Parameters,
    IReadOnlyList<ExperimentStep> Steps)
{
    /// <summary>The job name for a step: E, the number, S, the step, then one short word.</summary>
    public string JobName(int step, string word) => $"E{Number}S{step}{word}";
}
