namespace MercuryLaser.Experiments;

/// <summary>A setting of an experiment that Chris may change in experiments.json.</summary>
/// <param name="Name">The key in experiments.json.</param>
/// <param name="Meaning">What it does, in a few words.</param>
/// <param name="Unit">What the values measure.</param>
/// <param name="Default">The default values. A single number is a list of one.</param>
/// <param name="Min">The smallest allowed value.</param>
/// <param name="Max">The largest allowed value.</param>
/// <param name="MinCount">The fewest values allowed.</param>
/// <param name="MaxCount">The most values allowed. Equal to <paramref name="MinCount"/> means an exact count.</param>
public sealed record ExperimentParameter(
    string Name,
    string Meaning,
    ParameterUnit Unit,
    IReadOnlyList<double> Default,
    double Min,
    double Max,
    int MinCount = 1,
    int MaxCount = 1);
