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
    /// <summary>
    /// Goes up when an experiment's jobs change after it has run or been sent, so results from
    /// before and after cannot be confused. Shown to dad, and part of the job's name, from 2 on.
    /// </summary>
    public int Version { get; init; } = 1;

    /// <summary>False when the experiment must stay where it is, so it cannot be dragged about on the table.</summary>
    public bool CanMove { get; init; } = true;

    /// <summary>"Experiment 7", or "Experiment 19, version 2".</summary>
    public string Name => Version > 1 ? $"Experiment {Number}, version {Version}" : $"Experiment {Number}";

    /// <summary>What a step's job names and files start with: "E7S2", or "E19V2S1".</summary>
    public string StepCode(int step) => Version > 1 ? $"E{Number}V{Version}S{step}" : $"E{Number}S{step}";

    /// <summary>The job name for a step: its code, then one short word.</summary>
    public string JobName(int step, string word) => StepCode(step) + word;
}
