using MercuryLaser.Conversion;

namespace MercuryLaser.Experiments;

/// <summary>One thing dad does on the laser: set up, send a job, watch.</summary>
/// <param name="Title">Short name of the step.</param>
/// <param name="Material">What to put on the table. Its size is added from the job, unless <see cref="MaterialGivesSize"/>.</param>
/// <param name="SetUp">What to do before sending.</param>
/// <param name="WatchFor">What to look at while it runs.</param>
/// <param name="Build">Builds the job, or null when nothing is sent.</param>
/// <param name="IfSomethingGoesWrong">What to do when it looks wrong.</param>
/// <param name="ForChris">Notes for Chris, where technical words are allowed.</param>
public sealed record ExperimentStep(
    string Title,
    string Material,
    IReadOnlyList<string> SetUp,
    IReadOnlyList<string> WatchFor,
    Func<ExperimentContext, LaserJob>? Build,
    IReadOnlyList<string>? IfSomethingGoesWrong = null,
    string ForChris = "")
{
    /// <summary>
    /// False for a step whose job is sent but not run yet: the window then tells dad not to press
    /// Start, before and after sending. True (the default) for every ordinary step.
    /// </summary>
    public bool StartAfterSending { get; init; } = true;

    /// <summary>
    /// True when this step burns on the last step's piece, left where it was. The experiment
    /// must then not be dragged to another place in between.
    /// </summary>
    public bool SamePiece { get; init; }

    /// <summary>
    /// True when <see cref="Material"/> already says how big a piece is needed, because one piece
    /// at the front left sized for this job would be wrong. False (the default) for every step
    /// whose size <see cref="MaterialSize"/> works out from the job.
    /// </summary>
    public bool MaterialGivesSize { get; init; }

    /// <summary>
    /// Builds this step's job. A job that does not fit the table gets a message that fits an
    /// experiment, not the LightBurn advice from the job builder. Throws when the step sends nothing.
    /// </summary>
    public LaserJob BuildJob(ExperimentContext context)
    {
        if (Build is null) throw new InvalidOperationException("This step sends nothing.");
        try
        {
            return Build(context);
        }
        catch (InvalidOperationException error) when (error.Data.Contains(JobBuilder.OffBedKey))
        {
            throw new InvalidOperationException("This step does not fit on the table with these numbers. Tell Chris.", error);
        }
    }
}
