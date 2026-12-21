namespace MercuryLaser.Experiments;

/// <summary>The experiments list as the window shows it: each group's heading, then its experiments.</summary>
public static class ExperimentMenu
{
    /// <summary>Headings in group order, each followed by its experiments in number order. Empty groups are left out.</summary>
    public static IReadOnlyList<ExperimentMenuEntry> Entries(IReadOnlyList<Experiment> catalog)
    {
        List<ExperimentMenuEntry> entries = new();
        foreach (ExperimentGroup group in Enum.GetValues<ExperimentGroup>())
        {
            List<Experiment> members = catalog.Where(e => e.Group == group).OrderBy(e => e.Number).ToList();
            if (members.Count == 0) continue;
            entries.Add(new ExperimentMenuEntry(group.Heading(), null));
            entries.AddRange(members.Select(e => new ExperimentMenuEntry(Label(e), e)));
        }

        return entries;
    }

    /// <summary>"8. Does the air turn on?", with "(only when Chris asks)" after it when that applies.</summary>
    public static string Label(Experiment experiment) =>
        $"{experiment.Number}. {experiment.Title}" + (experiment.Version > 1 ? $" (version {experiment.Version})" : "") + (experiment.OnlyWhenChrisAsks ? " (only when Chris asks)" : "");

    /// <summary>
    /// The entry to select when <paramref name="wanted"/> was asked for. A heading cannot be
    /// picked, so the nearest experiment in the direction of travel is taken instead, or the
    /// nearest the other way when there is none. Returns -1 when the list has no experiments.
    /// </summary>
    public static int Selectable(IReadOnlyList<ExperimentMenuEntry> entries, int wanted, int previous)
    {
        if (wanted < 0 || wanted >= entries.Count) return previous;
        if (!entries[wanted].IsHeading) return wanted;

        int step = wanted < previous ? -1 : 1;
        for (int i = wanted + step; i >= 0 && i < entries.Count; i += step)
        {
            if (!entries[i].IsHeading) return i;
        }

        for (int i = wanted - step; i >= 0 && i < entries.Count; i -= step)
        {
            if (!entries[i].IsHeading) return i;
        }

        return -1;
    }
}
