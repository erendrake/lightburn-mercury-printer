using System.Text.RegularExpressions;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>Every step that sends tells dad how big a piece to lay down, and the piece is big enough.</summary>
public class MaterialSizeTests
{
    private static LaserJob Build(Experiment experiment, int stepNumber, params (string Name, double Value)[] changed)
    {
        Dictionary<string, IReadOnlyList<double>> overrides = changed.ToDictionary(c => c.Name, c => (IReadOnlyList<double>)[c.Value]);
        return experiment.Steps[stepNumber - 1].BuildJob(new ExperimentContext(new LaserSettings(), new ExperimentValues(experiment, overrides)));
    }

    private static string? SizeOf(int number, int stepNumber, params (string Name, double Value)[] changed)
    {
        Experiment experiment = ExperimentCatalog.Get(number);
        return MaterialSize.For(experiment.Steps[stepNumber - 1], Build(experiment, stepNumber, changed));
    }

    [Fact]
    public void Every_step_that_sends_gives_a_size_in_inches_and_mm()
    {
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            for (int s = 1; s <= experiment.Steps.Count; s++)
            {
                ExperimentStep step = experiment.Steps[s - 1];
                if (step.Build is null) continue;
                string? size = experiment.Number == 24 ? SizeOf(24, s, ("heightMm", 10)) : SizeOf(experiment.Number, s);
                string shown = string.Join(" ", StepSheet.Sections(step, size)[0].Lines);
                Assert.True(Regex.IsMatch(shown, @"\d+ inches") && Regex.IsMatch(shown, @"\d+ mm"), $"Experiment {experiment.Number} step {s} gives no size: \"{shown}\"");
                Assert.True(step.MaterialGivesSize == (size is null), $"Experiment {experiment.Number} step {s} gives its size twice or not at all.");
            }
        }
    }

    [Fact]
    public void No_step_sends_dad_to_the_picture_for_a_size()
    {
        // The picture on the screen is not life size, so it cannot say how big a piece to lay down.
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            foreach (ExperimentStep step in experiment.Steps)
            {
                Assert.All(step.SetUp.Append(step.Material), line => Assert.DoesNotContain("picture", line, StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    [Fact]
    public void Everything_the_laser_marks_lands_on_a_piece_of_that_size()
    {
        LaserSettings settings = new();
        double offsetPx = JobDecoder.XOffsetAt500Dpi * settings.Dpi / 500.0;
        foreach (Experiment experiment in ExperimentCatalog.All)
        {
            if (experiment.Number is 8 or 24) continue;      // their own resolutions; 24 has its own test below
            for (int s = 1; s <= experiment.Steps.Count; s++)
            {
                ExperimentStep step = experiment.Steps[s - 1];
                if (step.Build is null) continue;
                LaserJob job = Build(experiment, s);
                if (MaterialSize.For(step, job) is not string size) continue;

                MatchCollection sides = Regex.Matches(size, @"(\d+) inches");
                Assert.Equal(2, sides.Count);
                double widthMm = int.Parse(sides[0].Groups[1].Value) * Length.MillimetresPerInch;
                double depthMm = int.Parse(sides[1].Groups[1].Value) * Length.MillimetresPerInch;

                DecodedJob decoded = JobDecoder.Decode(job.Bytes);
                List<PixelPoint> marks = decoded.Cuts.SelectMany(c => new[] { c.From, c.To }).ToList();
                foreach (DecodedRow row in decoded.Rows)
                {
                    List<int> xs = row.BurnedXs().ToList();
                    if (xs.Count > 0) marks.AddRange([new PixelPoint(xs.Min(), row.Y), new PixelPoint(xs.Max(), row.Y)]);
                }

                double right = Length.Millimetres(marks.Max(p => p.X) - offsetPx, settings.Dpi);
                double back = settings.WorkspaceHeightMm - Length.Millimetres(marks.Min(p => p.Y), settings.Dpi);
                string who = $"Experiment {experiment.Number} step {s}";
                Assert.True(right <= widthMm, $"{who} marks {right:0.0} mm from the left but asks for {widthMm:0.0} mm.");
                Assert.True(back <= depthMm, $"{who} marks {back:0.0} mm from the front but asks for {depthMm:0.0} mm.");
            }
        }
    }

    [Fact]
    public void The_size_is_measured_from_the_table_corner_and_rounded_up_to_whole_inches()
    {
        // 100 x 60 mm of work, 30 mm in and 20 mm up, 25 mm spare: 155 x 105 mm.
        Assert.Equal(
            "It must be at least 7 inches (178 mm) wide and 5 inches (127 mm) deep, measured from the front left corner of the table.",
            SizeOf(3, 1));
    }

    [Fact]
    public void The_size_follows_a_number_Chris_changes()
    {
        Assert.Contains("11 inches (279 mm) wide", SizeOf(3, 1, ("widthMm", 210)));
    }

    [Fact]
    public void A_job_that_needs_the_whole_table_says_so()
    {
        string size = MaterialSize.Sentence(160, 405, MercuryMachine.TableXmm, MercuryMachine.TableYmm);

        Assert.Equal("It must be at least 8 inches (203 mm) wide and 16.1 inches (410 mm) deep (as deep as the table), measured from the front left corner of the table.", size);
    }

    [Fact]
    public void Experiment_21_asks_at_once_for_a_piece_that_holds_both_jobs()
    {
        Experiment memory = ExperimentCatalog.Get(21);
        string? both = SizeOf(21, 2);

        Assert.NotNull(both);
        Assert.EndsWith(both, memory.Steps[0].Material);
    }
}
