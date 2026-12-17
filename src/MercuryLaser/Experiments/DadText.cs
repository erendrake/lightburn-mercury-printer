using System.Text.RegularExpressions;

namespace MercuryLaser.Experiments;

/// <summary>Checks that the words dad reads stay plain: no technical terms, and every sending step says what to do and watch.</summary>
public static class DadText
{
    /// <summary>Words that belong in ForChris, never in dad's text.</summary>
    public static IReadOnlyList<string> BannedWords { get; } =
        new[] { "pen", "DPI", "raster", "vector", "mask", "RS", "PPI", "run-up", "HP-GL" };

    /// <summary>Every problem found in an experiment's text for dad, as a plain sentence.</summary>
    public static IEnumerable<string> Problems(Experiment experiment)
    {
        foreach (string word in BannedWords)
        {
            if (Contains(experiment.Title, word)) yield return $"Experiment {experiment.Number}: \"{word}\" in the title.";
        }

        for (int i = 0; i < experiment.Steps.Count; i++)
        {
            ExperimentStep step = experiment.Steps[i];
            string where = $"Experiment {experiment.Number}, step {i + 1}";

            foreach ((string field, IEnumerable<string> lines) in Fields(step))
            {
                foreach (string word in BannedWords)
                {
                    if (lines.Any(line => Contains(line, word))) yield return $"{where}: \"{word}\" in the {field}.";
                }
            }

            if (step.Build == null) continue;
            if (string.IsNullOrWhiteSpace(step.Material)) yield return $"{where}: the material is empty on a step that sends.";
            if (IsBlank(step.SetUp)) yield return $"{where}: the setup is empty on a step that sends.";
            if (IsBlank(step.WatchFor)) yield return $"{where}: there is nothing to watch for on a step that sends.";
        }
    }

    private static bool IsBlank(IReadOnlyList<string> lines) => lines.All(string.IsNullOrWhiteSpace);

    private static IEnumerable<(string Field, IEnumerable<string> Lines)> Fields(ExperimentStep step)
    {
        yield return ("title", new[] { step.Title });
        yield return ("material", new[] { step.Material });
        yield return ("setup", step.SetUp);
        yield return ("watch for", step.WatchFor);
        yield return ("if something goes wrong", step.IfSomethingGoesWrong ?? Array.Empty<string>());
    }

    // Letters only count as word characters, so "pen3" and "500dpi" are caught; a trailing s catches plurals.
    private static bool Contains(string text, string word) =>
        Regex.IsMatch(text, $@"(?<!\p{{L}}){Regex.Escape(word)}s?(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
