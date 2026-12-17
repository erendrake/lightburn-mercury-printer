namespace MercuryLaser.Experiments;

/// <summary>Heading text for <see cref="ExperimentGroup"/>.</summary>
public static class ExperimentGroupText
{
    /// <summary>The heading shown above the group's experiments.</summary>
    public static string Heading(this ExperimentGroup group) => group switch
    {
        ExperimentGroup.Everyday => "Everyday",
        ExperimentGroup.MeasuringTheMachine => "Measuring the machine",
        ExperimentGroup.FillSettings => "Fill settings",
        ExperimentGroup.OnlyWhenChrisAsks => "Only when Chris asks",
        ExperimentGroup.Stamps => "Stamps",
        _ => group.ToString(),
    };
}
