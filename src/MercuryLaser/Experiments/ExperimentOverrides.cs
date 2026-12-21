using System.Globalization;
using System.Text.Json;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments;

/// <summary>
/// What Chris changed in experiments.json: the power and speed limits, and new numbers for
/// some experiments. Bad content never throws: each problem becomes a plain line in
/// <see cref="Problems"/> and the experiment it touches keeps its own numbers.
/// </summary>
public sealed class ExperimentOverrides
{
    /// <summary>The name of the file, looked for the way pattern.json is.</summary>
    public const string FileName = "experiments.json";

    private const double MinSpeed = 0.1;

    private readonly Dictionary<int, Dictionary<string, IReadOnlyList<double>>> _byExperiment;

    private ExperimentOverrides(
        ExperimentLimits limits,
        Dictionary<int, Dictionary<string, IReadOnlyList<double>>> byExperiment,
        List<string> problems)
    {
        Limits = limits;
        _byExperiment = byExperiment;
        Problems = problems;
    }

    /// <summary>The most power and speed an experiment may use.</summary>
    public ExperimentLimits Limits { get; }

    /// <summary>Everything wrong with the file, as plain sentences. Empty when all is well.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>The values for an experiment: its defaults, plus any overrides that passed the checks.</summary>
    public ExperimentValues ValuesFor(Experiment experiment) =>
        _byExperiment.TryGetValue(experiment.Number, out Dictionary<string, IReadOnlyList<double>>? changed)
            ? new ExperimentValues(experiment, changed)
            : ExperimentValues.Defaults(experiment);

    /// <summary>
    /// Reads the file. With no path it looks in the current folder, then beside the program.
    /// A missing file means no overrides and no problems.
    /// </summary>
    public static ExperimentOverrides Load(string? path)
    {
        if (path is null)
        {
            string beside = Path.Combine(AppContext.BaseDirectory, FileName);
            if (File.Exists(FileName)) path = FileName;
            else if (File.Exists(beside)) path = beside;
            else return Parse("", ExperimentCatalog.All);
        }
        else if (!File.Exists(path))
        {
            return Parse("", ExperimentCatalog.All);
        }

        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Unreadable(ex.Message);
        }

        return Parse(text, ExperimentCatalog.All);
    }

    /// <summary>Reads JSON text against a catalog. Comments and trailing commas are allowed.</summary>
    public static ExperimentOverrides Parse(string json, IReadOnlyList<Experiment> catalog)
    {
        if (HasNoContent(json)) return new ExperimentOverrides(new ExperimentLimits(), new(), new());

        JsonDocumentOptions options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, options);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Unreadable("the file must be one { ... } block.");
            }

            return Read(document.RootElement, catalog);
        }
        catch (JsonException ex)
        {
            return Unreadable(ex.Message);
        }
    }

    // True for empty text, whitespace, or nothing but comments. Bad text is not empty: it goes on to be reported.
    private static bool HasNoContent(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return true;
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);
        Utf8JsonReader reader = new(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Allow });
        try
        {
            while (reader.Read())
            {
                if (reader.TokenType != JsonTokenType.Comment) return false;
            }

            return true;
        }
        catch (JsonException)
        {
            // The reader stopped after the last good comment: empty only when nothing but whitespace is left.
            return string.IsNullOrWhiteSpace(System.Text.Encoding.UTF8.GetString(bytes, (int)reader.BytesConsumed, bytes.Length - (int)reader.BytesConsumed));
        }
    }

    private static ExperimentOverrides Unreadable(string reason) =>
        new(new ExperimentLimits(), new(), new List<string> { $"{FileName} could not be read: {reason} Every experiment uses its own numbers." });

    private static ExperimentOverrides Read(JsonElement root, IReadOnlyList<Experiment> catalog)
    {
        List<string> problems = new();
        ExperimentLimits limits = new();
        Dictionary<int, Dictionary<string, IReadOnlyList<double>>> byExperiment = new();

        int limitsBlocks = 0;
        foreach (JsonProperty entry in root.EnumerateObject())
        {
            if (!entry.Name.Equals("limits", StringComparison.OrdinalIgnoreCase)) continue;
            limitsBlocks++;
            if (limitsBlocks == 1)
            {
                limits = ReadLimits(entry.Value, problems);
            }
            else if (limitsBlocks == 2)
            {
                problems.Add($"\"limits\" is in {FileName} twice, so the usual limits are used.");
            }
        }

        if (limitsBlocks > 1) limits = new ExperimentLimits();
        HashSet<int> seen = new();
        HashSet<int> repeated = new();

        foreach (JsonProperty entry in root.EnumerateObject())
        {
            if (entry.Name.Equals("limits", StringComparison.OrdinalIgnoreCase)) continue;
            if (!int.TryParse(entry.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
            {
                problems.Add($"\"{entry.Name}\" in {FileName} is not an experiment number or \"limits\".");
                continue;
            }

            Experiment? experiment = catalog.FirstOrDefault(e => e.Number == number);
            if (experiment is null)
            {
                problems.Add(ExperimentCatalog.Retired.Contains(number)
                    ? $"{FileName} mentions experiment {number}, which is finished and has been taken out."
                    : $"{FileName} mentions experiment {number}, but there is no experiment {number}.");
                continue;
            }

            if (!seen.Add(number))
            {
                if (repeated.Add(number)) problems.Add($"Experiment {number} is in {FileName} twice, so it keeps its own numbers.");
                byExperiment.Remove(number);
                continue;
            }

            int before = problems.Count;
            Dictionary<string, IReadOnlyList<double>> changed = ReadExperiment(experiment, entry.Value, limits, problems);
            if (problems.Count == before && changed.Count > 0) byExperiment[number] = changed;
        }

        return new ExperimentOverrides(limits, byExperiment, problems);
    }

    private static ExperimentLimits ReadLimits(JsonElement element, List<string> problems)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"\"limits\" in {FileName} must be a block such as {{ \"maxPower\": 100, \"maxSpeed\": 90 }}.");
            return new ExperimentLimits();
        }

        ExperimentLimits limits = new();
        HashSet<string> named = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!named.Add(property.Name))
            {
                problems.Add($"\"limits\" has \"{property.Name}\" in {FileName} twice, so the usual limits are used.");
                return new ExperimentLimits();
            }

            bool isPower = property.Name.Equals("maxPower", StringComparison.OrdinalIgnoreCase);
            bool isSpeed = property.Name.Equals("maxSpeed", StringComparison.OrdinalIgnoreCase);
            if (!isPower && !isSpeed)
            {
                problems.Add($"\"limits\" has no setting called \"{property.Name}\". Use maxPower or maxSpeed.");
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetDouble(out double value)
                || value < MinSpeed || value > 100)
            {
                problems.Add($"limits {property.Name} must be a number from {MinSpeed.ToString(CultureInfo.InvariantCulture)} to 100.");
                continue;
            }

            limits = isPower ? limits with { MaxPower = value } : limits with { MaxSpeed = value };
        }

        return limits;
    }

    private static Dictionary<string, IReadOnlyList<double>> ReadExperiment(
        Experiment experiment, JsonElement element, ExperimentLimits limits, List<string> problems)
    {
        Dictionary<string, IReadOnlyList<double>> changed = new(StringComparer.OrdinalIgnoreCase);
        string who = $"Experiment {experiment.Number}";
        if (element.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"{who} in {FileName} must be a block of settings such as {{ \"power\": 60 }}.");
            return changed;
        }

        HashSet<string> named = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!named.Add(property.Name))
            {
                problems.Add($"{who} has \"{property.Name}\" in {FileName} twice, so it keeps its own numbers.");
                continue;
            }

            ExperimentParameter? parameter = experiment.Parameters
                .FirstOrDefault(p => p.Name.Equals(property.Name, StringComparison.OrdinalIgnoreCase));
            if (parameter is null)
            {
                string known = experiment.Parameters.Count == 0
                    ? "It has no settings you can change."
                    : "It has: " + string.Join(", ", experiment.Parameters.Select(p => p.Name)) + ".";
                problems.Add($"{who} has no setting called \"{property.Name}\". {known}");
                continue;
            }

            List<double>? values = ReadNumbers(property.Value);
            if (values is null)
            {
                problems.Add($"{who}: {parameter.Name} must be a number or a list of numbers.");
                continue;
            }

            string? problem = Check(who, parameter, values, limits);
            if (problem is not null) problems.Add(problem);
            else changed[parameter.Name] = values;
        }

        return changed;
    }

    private static List<double>? ReadNumbers(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.TryGetDouble(out double single) ? new List<double> { single } : null;
        }

        if (element.ValueKind != JsonValueKind.Array) return null;
        List<double> values = new();
        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetDouble(out double value)) return null;
            values.Add(value);
        }

        return values;
    }

    private static string? Check(string who, ExperimentParameter parameter, List<double> values, ExperimentLimits limits)
    {
        string name = parameter.Name;
        if (values.Count < parameter.MinCount || values.Count > parameter.MaxCount)
        {
            string need = parameter.MinCount == parameter.MaxCount
                ? $"exactly {parameter.MinCount} {Noun(parameter.MinCount)}"
                : $"{parameter.MinCount} to {parameter.MaxCount} values";
            return $"{who} needs {need} for {name}.";
        }

        foreach (double value in values)
        {
            string shown = value.ToString("0.###", CultureInfo.InvariantCulture);
            switch (parameter.Unit)
            {
                case ParameterUnit.Dpi when !MercuryMachine.DpiChoices.Contains((int)value) || value != Math.Floor(value):
                    return $"{who}: {shown} is not a resolution the laser has for {name}. It has {string.Join(", ", MercuryMachine.DpiChoices)}.";
                case ParameterUnit.Count when value != Math.Floor(value):
                    return $"{who}: {name} {shown} must be a whole number.";
                case ParameterUnit.Speed when value < MinSpeed:
                    return $"{who}: {name} {shown} is too slow. The slowest allowed is {MinSpeed.ToString(CultureInfo.InvariantCulture)}.";
                case ParameterUnit.Speed when value > limits.MaxSpeed:
                    return $"{who}: {name} {shown} is faster than the limit of {limits.MaxSpeed.ToString("0.###", CultureInfo.InvariantCulture)} in {FileName}.";
                case ParameterUnit.Power when value > limits.MaxPower:
                    return $"{who}: {name} {shown} is stronger than the limit of {limits.MaxPower.ToString("0.###", CultureInfo.InvariantCulture)} in {FileName}.";
            }

            if (value < parameter.Min || value > parameter.Max)
            {
                return $"{who}: {name} {shown} must be between "
                       + $"{parameter.Min.ToString("0.###", CultureInfo.InvariantCulture)} and {parameter.Max.ToString("0.###", CultureInfo.InvariantCulture)}.";
            }
        }

        return null;
    }

    private static string Noun(int count) => count == 1 ? "value" : "values";
}
