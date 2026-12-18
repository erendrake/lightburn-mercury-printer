using System.Globalization;

namespace MercuryLaser.Experiments;

/// <summary>The parameter values for one experiment: its defaults, with any overrides from experiments.json.</summary>
public sealed class ExperimentValues
{
    private readonly Dictionary<string, ExperimentParameter> _parameters;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<double>> _overrides;
    private readonly IReadOnlyList<ExperimentParameter> _order;

    /// <summary>Builds the values for an experiment with the given overrides (throws when a name is not one of the experiment's).</summary>
    public ExperimentValues(Experiment experiment, IReadOnlyDictionary<string, IReadOnlyList<double>> overrides)
    {
        _order = experiment.Parameters;
        _parameters = experiment.Parameters.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        Dictionary<string, IReadOnlyList<double>> kept = new(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, IReadOnlyList<double>> pair in overrides)
        {
            if (!_parameters.ContainsKey(pair.Key))
            {
                throw new InvalidOperationException($"Experiment {experiment.Number} has no setting called \"{pair.Key}\".");
            }

            kept[pair.Key] = pair.Value.ToArray();
        }

        _overrides = kept;
    }

    /// <summary>The experiment's defaults, no overrides.</summary>
    public static ExperimentValues Defaults(Experiment experiment) =>
        new(experiment, new Dictionary<string, IReadOnlyList<double>>());

    /// <summary>The single value of a parameter. Throws when it holds more than one.</summary>
    public double One(string name)
    {
        IReadOnlyList<double> values = List(name);
        if (values.Count != 1) throw new InvalidOperationException($"\"{name}\" has {values.Count} values, not one.");
        return values[0];
    }

    /// <summary>All the values of a parameter.</summary>
    public IReadOnlyList<double> List(string name)
    {
        if (!_parameters.TryGetValue(name, out ExperimentParameter? parameter))
        {
            throw new InvalidOperationException($"This experiment has no setting called \"{name}\".");
        }

        return _overrides.TryGetValue(name, out IReadOnlyList<double>? changed) ? changed : parameter.Default;
    }

    /// <summary>True when Chris changed this parameter.</summary>
    public bool IsOverridden(string name) => _overrides.ContainsKey(name);

    /// <summary>A short line of the values, such as "power 60 (changed by Chris), speeds 50 / 20".</summary>
    public string Describe()
    {
        List<string> parts = new();
        foreach (ExperimentParameter parameter in _order)
        {
            IReadOnlyList<double> values = List(parameter.Name);
            string text = string.Join(" / ", values.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));
            string mark = IsOverridden(parameter.Name) ? " (changed by Chris)" : "";
            parts.Add($"{parameter.Name} {text}{mark}");
        }

        return string.Join(", ", parts);
    }
}
