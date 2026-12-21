using MercuryLaser.Experiments.Catalog;

namespace MercuryLaser.Experiments;

/// <summary>Every experiment, in number order.</summary>
public static class ExperimentCatalog
{
    /// <summary>All experiments still in use.</summary>
    public static IReadOnlyList<Experiment> All { get; } = new List<Experiment>
    {
        MaterialSettingsExperiment.Create(),
        FaintestMarkExperiment.Create(),
        ShowWhereExperiment.Create(),
        OutlinePowerExperiment.Create(),
        MeasuringSheetExperiment.Create(),
        PassesExperiment.Create(),
        AirExperiment.Create(),
        ResolutionExperiment.Create(),
        CuttingThroughExperiment.Create(),
        CutWidthExperiment.Create(),
        SameSpotTwiceExperiment.Create(),
        CornersExperiment.Create(),
        RowDirectionExperiment.Create(),
        AngledFillExperiment.Create(),
        RunUpExperiment.Create(),
        RowSpacingExperiment.Create(),
        BottomUpExperiment.Create(),
        RelativeStartExperiment.Create(),
        PenChangeExperiment.Create(),
        MemoryExperiment.Create(),
        ShapesExperiment.Create(),
        LargeJobExperiment.Create(),
        StampExperiment.Create(),
        GrayMatchExperiment.Create(),
        MaterialGridExperiment.Create(),
        DotsOrShadesExperiment.Create(),
    };

    /// <summary>
    /// Numbers of experiments that are finished and gone. A number is never used again, so an
    /// old log line or job name always means the same experiment. The answers are in docs/testing.md.
    /// </summary>
    public static IReadOnlyList<int> Retired { get; } = [20, 23];

    /// <summary>The experiment with this number.</summary>
    public static Experiment Get(int number)
    {
        foreach (Experiment experiment in All)
        {
            if (experiment.Number == number) return experiment;
        }

        if (Retired.Contains(number)) throw new InvalidOperationException($"Experiment {number} is finished and has been taken out.");

        int max = All.Count == 0 ? 0 : All.Max(e => e.Number);
        throw new InvalidOperationException(max == 0
            ? $"There is no experiment {number}."
            : $"There is no experiment {number}. They are numbered 1 to {max}.");
    }
}
