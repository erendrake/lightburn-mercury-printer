using System.Text.RegularExpressions;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>Experiments 18, 19, 21, 22 and 24: the only-when-Chris-asks forms, read back with JobDecoder.</summary>
public class ChrisAsksExperiments2Tests
{
    private const string Untried = FillSettingsText.UntriedText;
    private const string OffTable = "This step does not fit on the table with these numbers. Tell Chris.";
    private const int Dpi = 500;

    private static Experiment[] All() =>
    [
        RelativeStartExperiment.Create(), PenChangeExperiment.Create(),
        MemoryExperiment.Create(), ShapesExperiment.Create(), LargeJobExperiment.Create(),
    ];

    private static Dictionary<string, IReadOnlyList<double>> Small24() => new() { ["heightMm"] = new double[] { 10 } };

    private static LaserJob BuildStep(Experiment experiment, int step, Dictionary<string, IReadOnlyList<double>>? overrides = null)
    {
        if (experiment.Number == 24 && overrides is null) overrides = Small24();
        ExperimentValues values = new(experiment, overrides ?? new Dictionary<string, IReadOnlyList<double>>());
        return experiment.Steps[step].BuildJob(new ExperimentContext(new LaserSettings(), values));
    }

    private static DecodedJob Decode(Experiment experiment, int step) => JobDecoder.Decode(BuildStep(experiment, step).Bytes);

    private static int Px(double mm) => (int)Math.Round(mm * Dpi / 25.4);

    [Fact]
    public void All_are_only_when_Chris_asks_and_start_by_saying_so()
    {
        foreach (Experiment experiment in All())
        {
            Assert.True(experiment.OnlyWhenChrisAsks, $"Experiment {experiment.Number}");
            Assert.Equal(ExperimentGroup.OnlyWhenChrisAsks, experiment.Group);
            Assert.Equal("Only do this when Chris asks you to.", experiment.Steps[0].SetUp[0]);
        }
    }

    [Theory]
    [InlineData(18, 0)]
    [InlineData(19, 0)]
    [InlineData(19, 1)]
    [InlineData(21, 0)]
    [InlineData(22, 0)]
    [InlineData(24, 0)]
    public void First_runs_of_untried_forms_say_so(int number, int step)
    {
        Experiment experiment = All().Single(e => e.Number == number);
        Assert.Contains(Untried, experiment.Steps[step].SetUp);
    }

    [Fact]
    public void Every_shape_step_says_it_has_not_been_tried()
    {
        foreach (ExperimentStep step in ShapesExperiment.Create().Steps) Assert.Contains(Untried, step.SetUp);
    }

    [Fact]
    public void Dad_text_passes_and_never_repeats_the_send_line()
    {
        foreach (Experiment experiment in All())
        {
            Assert.Empty(DadText.Problems(experiment));
            foreach (ExperimentStep step in experiment.Steps)
            {
                IEnumerable<string> dad = step.SetUp.Concat(step.WatchFor).Concat(step.IfSomethingGoesWrong ?? Array.Empty<string>()).Append(step.Title).Append(step.Material);
                foreach (string line in dad)
                {
                    Assert.DoesNotContain("\u2014", line);
                    Assert.False(Regex.IsMatch(line, @"\bcut", RegexOptions.IgnoreCase), $"Experiment {experiment.Number}: \"{line}\" says cut.");
                }

                if (step.Build is null) continue;
                foreach (string line in step.SetUp)
                {
                    Assert.DoesNotContain("Send the job", line);
                    Assert.DoesNotContain("press Start", line);
                }
            }
        }
    }

    [Fact]
    public void Every_default_job_passes_the_limit_check()
    {
        foreach (Experiment experiment in All())
        {
            for (int i = 0; i < experiment.Steps.Count; i++)
            {
                if (experiment.Steps[i].Build is null) continue;
                LaserJob job = BuildStep(experiment, i);
                IReadOnlyList<string> warnings = JobLimitCheck.Warnings(job, new ExperimentLimits());
                Assert.True(warnings.Count == 0, $"Experiment {experiment.Number} step {i + 1}: {string.Join(" ", warnings)}");
                Assert.NotNull(job.Picture);
                Assert.NotEmpty(job.Picture!.Shapes);
                Assert.NotEmpty(job.Report);
            }
        }
    }

    // ---- 18 ----

    [Fact]
    public void Experiment_18_starts_from_the_head_with_a_line_square_and_no_park()
    {
        DecodedJob job = Decode(RelativeStartExperiment.Create(), 0);
        Assert.True(job.StartsRelative);
        Assert.DoesNotContain(job.Commands, c => c.StartsWith("PA"));
        Assert.Empty(job.Rows);
        Assert.Equal(4, job.Cuts.Count);
        Assert.Equal(new[] { 1 }, job.PenSelections.Distinct());
        Assert.Equal(new PenSetting(100, 20), job.Pens[0]);

        // Measured from the head: the square's corner is 30 mm right and 30 mm in front.
        List<PixelPoint> points = job.CutPoints(1);
        Assert.Equal(Px(30), points.Min(p => p.X));
        Assert.Equal(Px(30), points.Min(p => p.Y));
        Assert.Equal(Px(50), points.Max(p => p.X));
        Assert.Equal(Px(50), points.Max(p => p.Y));
        // It fits in 60 x 60 mm from the start, and the job ends without a park move.
        Assert.All(points, p => Assert.InRange(p.X, 0, Px(60)));
        Assert.All(points, p => Assert.InRange(p.Y, 0, Px(60)));
        Assert.EndsWith("PU;PG;", job.CommandText);
        Assert.Contains(job.End, points);
    }

    [Fact]
    public void Experiment_18_picture_shows_the_square_30_mm_in_from_the_home_corner()
    {
        LaserJob job = BuildStep(RelativeStartExperiment.Create(), 0);
        List<Point2> outline = job.Picture!.Shapes.Single().Outlines.Single().ToList();
        Assert.Equal(30, outline.Min(p => p.X), 3);
        Assert.Equal(30, outline.Min(p => p.Y), 3);
        Assert.Equal(50, outline.Max(p => p.X), 3);
        Assert.Equal(50, outline.Max(p => p.Y), 3);
        Assert.Contains("relative to the head", RelativeStartExperiment.Create().ForChris);
    }

    // ---- 19 ----

    [Fact]
    public void Experiment_19_is_version_2_everywhere_it_is_named()
    {
        Experiment experiment = PenChangeExperiment.Create();
        Assert.Equal("Experiment 19, version 2", experiment.Name);
        Assert.Equal("EXPERIMENT 19, VERSION 2  -  STEP 1 OF 2", StepSheet.Heading(experiment, 0));
        Assert.Contains("(version 2)", ExperimentMenu.Label(experiment));
        Assert.Equal("E19V2S1SamePen", Decode(experiment, 0).Name);
        Assert.Equal("E19V2S2NextPen", Decode(experiment, 1).Name);
        Assert.All(experiment.Steps, step => Assert.Contains(step.SetUp, line => line.StartsWith("Switch the laser off")));
    }

    [Fact]
    public void Experiment_19_step_1_sends_all_16_between_two_squares_of_the_same_pen()
    {
        DecodedJob job = Decode(PenChangeExperiment.Create(), 0);
        Assert.Equal(new PenSetting(100, 10), job.Pens[0]);
        List<PenSetting> sent = Assert.Single(job.Redefinitions);
        Assert.Equal(16, sent.Count);
        Assert.Equal(new PenSetting(100, 90), sent[0]);
        Assert.Equal(job.Pens.Skip(1), sent.Skip(1));
        Assert.Equal(new[] { 1, 1, 1 }, job.PenSelections);   // the start selects twice, then again after the block
        Assert.Equal(8, job.CutsFor(1).Count());

        // Square A, then the block, then square B, to the right of A.
        int block = job.Commands.IndexOf("FS90");
        Assert.Equal(4, job.Commands.Take(block).Count(c => c.StartsWith("PD")));
        Assert.Equal(4, job.Commands.Skip(block).Count(c => c.StartsWith("PD")));
        Assert.True(job.Cuts[4].From.X > job.Cuts.Take(4).Max(c => c.To.X));
    }

    [Fact]
    public void Experiment_19_step_2_sends_a_block_of_16_with_the_second_setting_high()
    {
        DecodedJob job = Decode(PenChangeExperiment.Create(), 1);
        Assert.Equal(new PenSetting(100, 10), job.Pens[0]);
        Assert.Equal(new PenSetting(100, 10), job.Pens[1]);
        List<PenSetting> block = Assert.Single(job.Redefinitions);
        Assert.Equal(16, block.Count);
        Assert.Equal(new PenSetting(100, 10), block[0]);
        Assert.Equal(new PenSetting(100, 90), block[1]);
        Assert.All(block.Skip(2), p => Assert.Equal(job.Pens[2], p));
        Assert.Equal(new[] { 1, 1, 2 }, job.PenSelections);   // the start selects twice
        Assert.Equal(4, job.CutsFor(1).Count());
        Assert.Equal(4, job.CutsFor(2).Count());
        Assert.True(job.Commands.IndexOf("SP2") > job.Commands.IndexOf("FS90"));
    }

    // ---- 21 ----

    [Fact]
    public void Experiment_21_names_its_jobs_with_long_and_mixed_case_names()
    {
        Experiment experiment = MemoryExperiment.Create();
        Assert.Equal("E21S1ABCDEFGHIJKLMNOPQRSTUVWXYZ", Decode(experiment, 0).Name);
        Assert.Equal("E21S2 Mixed Case Name", Decode(experiment, 1).Name);
    }

    [Fact]
    public void Experiment_21_sends_a_square_then_a_cross_and_then_nothing()
    {
        Experiment experiment = MemoryExperiment.Create();
        Assert.Equal(4, experiment.Steps.Count);
        Assert.Null(experiment.Steps[2].Build);
        Assert.Null(experiment.Steps[3].Build);
        Assert.False(experiment.Steps[0].StartAfterSending);
        Assert.False(experiment.Steps[1].StartAfterSending);

        DecodedJob square = Decode(experiment, 0), cross = Decode(experiment, 1);
        Assert.Equal(4, square.Cuts.Count);
        Assert.Equal(2, cross.Cuts.Count);
        Assert.Equal(new PenSetting(200, 10), square.Pens[0]);
        // The cross sits to the right of the square, so the two are told apart on the cardboard.
        Assert.True(cross.Cuts.Min(c => Math.Min(c.From.X, c.To.X)) > square.Cuts.Max(c => Math.Max(c.From.X, c.To.X)));
    }

    [Fact]
    public void Experiment_21_send_only_steps_get_the_do_not_start_line_instead_of_the_usual_one()
    {
        Experiment experiment = MemoryExperiment.Create();
        foreach (ExperimentStep step in experiment.Steps.Take(2))
        {
            List<string> lines = StepSheet.Sections(step).SelectMany(section => section.Lines).ToList();
            Assert.Contains("Then click Send. Do not press Start on the laser this time.", lines);
            Assert.DoesNotContain(StepSheet.SendLine, lines);
        }

        // Every other sending step in the catalog keeps the usual line.
        foreach (Experiment other in ExperimentCatalog.All)
        {
            foreach (ExperimentStep step in other.Steps)
            {
                if (step.Build is null || !step.StartAfterSending) continue;
                Assert.Contains(StepSheet.SendLine, StepSheet.Sections(step).SelectMany(section => section.Lines));
            }
        }

        Assert.Equal(2, ExperimentCatalog.All.SelectMany(e => e.Steps).Count(step => !step.StartAfterSending));
    }

    // ---- 22 ----

    public static TheoryData<int, string> ProbeSteps() => new()
    {
        { 0, "CI" }, { 1, "AA" }, { 2, "AR" }, { 3, "EA" }, { 4, "ER" }, { 5, "EW" }, { 6, "BZ" }, { 7, "BR" },
    };

    [Theory]
    [MemberData(nameof(ProbeSteps))]
    public void Experiment_22_sends_the_control_square_first_and_the_probe_last(int step, string command)
    {
        DecodedJob job = Decode(ShapesExperiment.Create(), step);
        string probe = Assert.Single(job.Probes);
        Assert.StartsWith(command, probe);

        // The first four lines are the 20 mm control square.
        List<CutSegment> square = job.Cuts.Take(4).ToList();
        int left = square.Min(c => c.From.X), right = square.Max(c => c.From.X);
        int top = square.Min(c => c.From.Y), bottom = square.Max(c => c.From.Y);
        Assert.InRange(right - left, Px(20) - 1, Px(20) + 1);
        Assert.InRange(bottom - top, Px(20) - 1, Px(20) + 1);
        Assert.Equal(square[0].From, square[3].To);

        // The same shape as short lines comes next, then the probe, with nothing after it but the end.
        Assert.True(job.Cuts.Count > 12, "The shape beside the square should be many short lines.");
        int probeAt = job.Commands.IndexOf(probe);
        Assert.True(job.Commands.FindLastIndex(c => c.StartsWith("PD") && c.Length > 2 && c.Contains(',')) < probeAt);
        Assert.Equal(new[] { "PU", "PU", "PG" }, job.Commands.Skip(probeAt + 1).Where(c => !c.StartsWith("PA") && c != "PR"));
    }

    [Theory]
    [MemberData(nameof(ProbeSteps))]
    public void Experiment_22_leaves_room_round_the_probe(int step, string command)
    {
        LaserJob built = BuildStep(ShapesExperiment.Create(), step);
        DecodedJob job = JobDecoder.Decode(built.Bytes);
        Assert.StartsWith(command, job.Probes[0]);
        int probeAt = job.Commands.IndexOf(job.Probes[0]);
        // The head is at the probe's start when the shape is sent: the last travel before it ends there.
        int lastLine = job.Commands.FindLastIndex(probeAt, c => c.StartsWith("PD") && c.Contains(','));
        PixelPoint start = job.Cuts[^1].To;
        foreach (string c in job.Commands.Skip(lastLine + 1).Take(probeAt - lastLine - 1))
        {
            if (c.StartsWith("PU") && c.Length > 2) start = Offset(start, c[2..]);
        }

        int r = Px(10);
        foreach (CutSegment cut in job.Cuts)
        {
            foreach (PixelPoint p in new[] { cut.From, cut.To })
            {
                bool inside = p.X > start.X - r && p.X < start.X + 2 * r && p.Y > start.Y - r && p.Y < start.Y + r;
                Assert.False(inside, $"Line point {p} is within the probe's room round {start}.");
            }
        }

        int xOffset = MercuryMachine.XOffset(Dpi);
        Assert.InRange((start.X - xOffset + 2 * r) * 25.4 / Dpi, 0, MercuryMachine.TableXmm);
        Assert.InRange((start.Y + r) * 25.4 / Dpi, 0, MercuryMachine.TableYmm);
        Assert.InRange((start.Y - r) * 25.4 / Dpi, 0, MercuryMachine.TableYmm);
    }

    private static PixelPoint Offset(PixelPoint from, string args)
    {
        string[] parts = args.Split(',');
        return new PixelPoint(from.X + int.Parse(parts[0]), from.Y + int.Parse(parts[1]));
    }

    [Fact]
    public void Experiment_22_has_one_step_per_shape_and_the_agreed_wording()
    {
        Experiment experiment = ShapesExperiment.Create();
        Assert.Equal(Enum.GetValues<ShapeProbe>().Length, experiment.Steps.Count);
        Assert.All(experiment.Steps, s => Assert.Equal(
            ["If the panel shows an error or the head stops, switch the laser off and on, tell Chris, then go to the next step."],
            s.IfSomethingGoesWrong));
        Assert.Contains("unseen", experiment.ForChris);
    }

    [Fact]
    public void Experiment_22_job_names_name_the_shape()
    {
        Experiment experiment = ShapesExperiment.Create();
        for (int i = 0; i < experiment.Steps.Count; i++)
        {
            Assert.Matches($"^E22S{i + 1}[A-Za-z][A-Za-z0-9]*$", Decode(experiment, i).Name);
        }
    }

    // ---- 24 ----

    [Fact]
    public void Experiment_24_burns_nothing_with_rows_that_do_not_compress()
    {
        DecodedJob job = Decode(LargeJobExperiment.Create(), 0);
        Assert.Equal(new PenSetting(900, 0), job.Pens[0]);
        Assert.Contains("ESC*t1000R", job.Commands);
        Assert.Equal((int)Math.Round(10 * 1000 / 25.4), job.Rows.Count);   // 10 mm at 1000 DPI
        foreach (DecodedRow row in job.Rows)
        {
            byte[] content = row.Pixels.Where(b => b != 0).ToArray();
            Assert.True(content.Length > 100);
            for (int i = 0; i < content.Length; i++) Assert.Equal(i % 2 == 0 ? 0xAA : 0x55, content[i]);
        }
    }

    [Fact]
    public void Experiment_24_estimate_matches_a_small_build()
    {
        Experiment experiment = LargeJobExperiment.Create();
        ExperimentValues values = new(experiment, Small24());
        LaserJob job = experiment.Steps[0].BuildJob(new ExperimentContext(new LaserSettings(), values));
        long estimate = LargeJobExperiment.EstimatedBytes(values);
        Assert.InRange(job.Bytes.Length - estimate, 0, 1000);
    }

    [Fact]
    public void Experiment_24_default_is_bigger_than_the_laser_memory_without_building_it()
    {
        Experiment experiment = LargeJobExperiment.Create();
        long estimate = LargeJobExperiment.EstimatedBytes(ExperimentValues.Defaults(experiment));
        Assert.True(estimate > 16L * 1024 * 1024, $"{estimate:N0} bytes is not over 16 MB.");
    }

    [Fact]
    public void Experiment_24_says_what_to_do_when_the_send_fails_and_nothing_untrue_about_waiting()
    {
        Experiment experiment = LargeJobExperiment.Create();
        ExperimentStep step = experiment.Steps[0];
        Assert.Contains("If the window says Not sent, do not send it again, even if the window says to, and do not delete anything on the laser's panel. " +
                        "Write down what the panel shows, and tell Chris. That is a useful answer too.", step.WatchFor);
        Assert.Contains("This job is very large, so sending it takes longer than usual: up to about 40 seconds.", step.SetUp);
        Assert.DoesNotContain(step.SetUp.Concat(step.WatchFor), line => line.Contains("minutes"));
        Assert.Contains("covers the whole write", experiment.ForChris);
        Assert.Contains("send log", experiment.ForChris);
        Assert.DoesNotContain("trickles", experiment.ForChris);
    }

    [Fact]
    public void Experiment_24_fits_the_table_at_its_largest_height()
    {
        Experiment experiment = LargeJobExperiment.Create();
        ExperimentParameter height = experiment.Parameters.Single(p => p.Name == "heightMm");
        Assert.Equal(new double[] { 400 }, height.Default);

        // A narrow job at the tallest allowed height and a low resolution, so it builds quickly.
        Dictionary<string, IReadOnlyList<double>> tall = new()
        {
            ["widthMm"] = new double[] { 10 }, ["heightMm"] = new double[] { height.Max }, ["dpi"] = new double[] { 200 },
        };
        DecodedJob job = JobDecoder.Decode(BuildStep(experiment, 0, tall).Bytes);
        Assert.Contains("ESC*t200R", job.Commands);
        double topMm = job.Rows.Min(r => r.Y) * 25.4 / 200, bottomMm = (job.Rows.Max(r => r.Y) + 1) * 25.4 / 200;
        Assert.InRange(bottomMm - topMm, height.Max - 0.2, height.Max + 0.2);
        Assert.InRange(topMm, 0, MercuryMachine.TableYmm);
        Assert.InRange(bottomMm, 0, MercuryMachine.TableYmm);
    }

    // ---- across them ----

    public static TheoryData<int, int> TableSteps() => new()
    {
        { 19, 0 }, { 19, 1 }, { 21, 0 }, { 21, 1 }, { 22, 0 }, { 22, 7 }, { 24, 0 },
    };

    [Theory]
    [MemberData(nameof(TableSteps))]
    public void A_bed_too_small_gives_the_plain_table_message(int number, int step)
    {
        Experiment experiment = All().Single(e => e.Number == number);
        LaserSettings small = new() { WorkspaceHeightMm = 30 };
        ExperimentContext context = new(small, ExperimentValues.Defaults(experiment));      // 24 at full size: refused before anything is built
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => experiment.Steps[step].BuildJob(context));
        Assert.Equal(OffTable, error.Message);
    }

    public static TheoryData<int, int> WriterSteps() => new() { { 25, 0 }, { 25, 1 } };

    [Theory]
    [MemberData(nameof(WriterSteps))]
    public void The_stamp_uses_the_shared_table_check(int number, int step)
    {
        Experiment experiment = ExperimentCatalog.Get(number);
        LaserSettings small = new() { WorkspaceWidthMm = 150, WorkspaceHeightMm = 30 };
        ExperimentContext context = new(small, ExperimentValues.Defaults(experiment));
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => experiment.Steps[step].BuildJob(context));
        Assert.Equal(OffTable, error.Message);
        Assert.True(error.InnerException?.Data.Contains(JobBuilder.OffBedKey));
    }

    [Theory]
    [InlineData(19, 0)]
    [InlineData(19, 1)]
    public void A_lower_power_limit_catches_the_high_setting(int number, int step)
    {
        Experiment experiment = All().Single(e => e.Number == number);
        IReadOnlyList<string> warnings = JobLimitCheck.Warnings(BuildStep(experiment, step), new ExperimentLimits(MaxPower: 50));
        Assert.Contains(warnings, w => w.Contains("power 90"));
    }

    [Fact]
    public void Experiment_21_says_held_jobs_stay_if_dad_stops_partway()
    {
        Experiment experiment = MemoryExperiment.Create();
        for (int step = 0; step < 3; step++) Assert.Contains(MemoryExperiment.HeldJobs, experiment.Steps[step].IfSomethingGoesWrong!);
        Assert.Contains("clear them", experiment.ForChris);
        Assert.Empty(DadText.Problems(experiment));
    }
}
