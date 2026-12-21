using System.Globalization;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;

namespace MercuryLaser.Cli;

/// <summary>
/// `mercury experiment`: lists the experiments or writes the job files of one. It only
/// ever writes .prn files; sending is done from the Experiments window.
/// </summary>
public static class ExperimentCommand
{
    /// <summary>Lists every experiment with its settings.</summary>
    public static int List(ExperimentOverrides overrides)
    {
        PrintProblems(overrides);
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            Console.WriteLine($"{experiment.Number}. {experiment.Title}{(experiment.Version > 1 ? $" (version {experiment.Version})" : "")}  [{experiment.Group.Heading()}]");
            ExperimentValues values = overrides.ValuesFor(experiment);
            foreach (ExperimentParameter parameter in experiment.Parameters)
            {
                string text = string.Join(" / ", values.List(parameter.Name).Select(v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)));
                string mark = values.IsOverridden(parameter.Name) ? "  (changed in experiments.json)" : "";
                Console.WriteLine($"    {parameter.Name} = {text}{mark}  {parameter.Meaning}");
            }
        }

        return 0;
    }

    /// <summary>Writes the job file of one step, or of every step that sends something. Files go in <paramref name="folder"/>.</summary>
    public static int Write(LaserSettings settings, ExperimentOverrides overrides, string numberText, string? stepText, string? outputPath, string folder = ".")
    {
        if (!int.TryParse(numberText, NumberStyles.None, CultureInfo.InvariantCulture, out int number)) throw new InvalidOperationException($"\"{numberText}\" is not an experiment number. Use `mercury experiment list` to see them.");
        PrintProblems(overrides);
        return Write(settings, overrides, ExperimentCatalog.Get(number), stepText, outputPath, folder);
    }

    /// <summary>The same for an experiment already in hand (the catalog's, or one built for a test).</summary>
    public static int Write(LaserSettings settings, ExperimentOverrides overrides, Experiment experiment, string? stepText, string? outputPath, string folder = ".")
    {
        int number = experiment.Number;
        ExperimentValues values = overrides.ValuesFor(experiment);
        ExperimentContext context = new(settings, values);

        List<int> steps = new();
        if (stepText is null)
        {
            for (int s = 1; s <= experiment.Steps.Count; s++)
            {
                if (experiment.Steps[s - 1].Build is not null) steps.Add(s);
            }
        }
        else
        {
            if (!int.TryParse(stepText, NumberStyles.None, CultureInfo.InvariantCulture, out int step) || step < 1 || step > experiment.Steps.Count)
            {
                throw new InvalidOperationException($"Experiment {number} has steps 1 to {experiment.Steps.Count}.");
            }

            steps.Add(step);
        }

        if (outputPath is not null && steps.Count != 1)
        {
            throw new InvalidOperationException("-o can only be used with one step, such as `mercury experiment 7 2 -o job.prn`.");
        }

        Console.WriteLine($"{experiment.Name}: {experiment.Title}");
        if (experiment.ForChris.Length > 0) Console.WriteLine($"For Chris: {experiment.ForChris}");
        Console.WriteLine(values.Describe());
        foreach (int s in steps)
        {
            ExperimentStep step = experiment.Steps[s - 1];
            if (step.Build is null)
            {
                Console.WriteLine($"Step {s} sends nothing.");
                continue;
            }

            LaserJob job = step.BuildJob(context);
            string path = outputPath ?? Path.Combine(folder, $"{experiment.StepCode(s)}.prn");
            File.WriteAllBytes(path, job.Bytes);
            Console.WriteLine($"Step {s}: {step.Title}");
            Console.WriteLine(string.Join(" ", StepSheet.Sections(step, MaterialSize.For(step, job))[0].Lines));
            foreach (string warning in JobLimitCheck.Warnings(job, overrides.Limits)) Console.WriteLine(warning);
            Console.WriteLine(job.Report);
            if (step.ForChris.Length > 0) Console.WriteLine($"For Chris: {step.ForChris}");
            Console.WriteLine($"Wrote {path} ({job.Bytes.Length:N0} bytes).");
        }

        return 0;
    }

    private static void PrintProblems(ExperimentOverrides overrides)
    {
        foreach (string problem in overrides.Problems) Console.WriteLine(problem);
    }
}
