namespace MercuryLaser.Experiments;

/// <summary>
/// What the Experiments window says for one step, in order. The experiment's own words are
/// used as they are; this only decides the headings and which parts appear.
/// </summary>
public static class StepSheet
{
    /// <summary>The line between the setup and what to watch for, on a step that sends.</summary>
    public const string SendLine = "Then click Send, and press Start on the laser.";

    /// <summary>The same line for a step whose job is sent but not started (<see cref="ExperimentStep.StartAfterSending"/> false).</summary>
    public const string SendOnlyLine = "Then click Send. Do not press Start on the laser this time.";

    /// <summary>What the setup starts with once dad has dragged the experiment, because its own words say front left.</summary>
    public const string MovedLine = "You moved this experiment. Where it says front left, lay the material under the shapes in the picture instead.";

    /// <summary>"EXPERIMENT 8  -  STEP 2 OF 5".</summary>
    /// <param name="experiment">The experiment.</param>
    /// <param name="stepIndex">The step, counted from 0.</param>
    public static string Heading(Experiment experiment, int stepIndex) =>
        $"{experiment.Name.ToUpperInvariant()}  -  STEP {stepIndex + 1} OF {experiment.Steps.Count}";

    /// <summary>The parts of a step, leaving out any that would be empty.</summary>
    /// <param name="step">The step.</param>
    /// <param name="materialSize">How big the material must be (<see cref="MaterialSize.For"/>). Null when there is nothing to add.</param>
    /// <param name="moved">True when dad dragged the experiment away from the front left.</param>
    public static IReadOnlyList<StepSection> Sections(ExperimentStep step, string? materialSize = null, bool moved = false)
    {
        List<StepSection> sections = new();
        if (!string.IsNullOrWhiteSpace(step.Material))
        {
            IReadOnlyList<string> needed = materialSize is null ? [step.Material] : [step.Material.TrimEnd('.') + ".", materialSize];
            sections.Add(new StepSection("You need:", needed, Numbered: false));
        }

        if (moved && step.Build is not null && !step.SamePiece) sections.Add(new StepSection("", [MovedLine], Numbered: false));
        AddNumbered(sections, "Set up", step.SetUp);
        if (step.Build is not null) sections.Add(new StepSection("", [step.StartAfterSending ? SendLine : SendOnlyLine], Numbered: false));
        AddNumbered(sections, "What you should see", step.WatchFor);
        AddNumbered(sections, "If something goes wrong", step.IfSomethingGoesWrong ?? []);
        return sections;
    }

    /// <summary>The small line for Chris: the experiment's and the step's notes, then the values in use.</summary>
    public static string ForChris(Experiment experiment, ExperimentStep step, ExperimentValues values)
    {
        List<string> parts = new();
        foreach (string note in new[] { experiment.ForChris, step.ForChris })
        {
            string trimmed = note.Trim();
            if (trimmed.Length == 0) continue;
            parts.Add(trimmed.EndsWith('.') || trimmed.EndsWith('!') || trimmed.EndsWith('?') ? trimmed : trimmed + ".");
        }

        string described = values.Describe();
        if (described.Length > 0) parts.Add(described);
        return "For Chris: " + (parts.Count == 0 ? "nothing to note." : string.Join(" ", parts));
    }

    private static void AddNumbered(List<StepSection> sections, string heading, IReadOnlyList<string> lines)
    {
        List<string> kept = lines.Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        if (kept.Count > 0) sections.Add(new StepSection(heading, kept, Numbered: true));
    }
}
