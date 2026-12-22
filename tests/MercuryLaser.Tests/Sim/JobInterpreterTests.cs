using System.Text;
using MercuryLaser.Configuration;
using MercuryLaser.Experiments;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Sim;

public class JobInterpreterTests
{
    private const string Setup = "\x1b*t500R;\x1b*b1M;";

    private static JobRun Read(byte[] job) => JobInterpreter.Read(job, SettingPlaces.AtPowerOn, JobInterpreter.Home, new LaserBeliefs());

    private static JobRun Read(string job) => Read(Encoding.Latin1.GetBytes(job));

    private static IEnumerable<string> Problems(JobRun run) => run.Notes.Where(n => n.Kind == RunNoteKind.Problem).Select(n => n.Text);

    /// <summary>The simulator's reader and the tests' own decoder were written apart. They must see the same work.</summary>
    private static void SeesWhatTheDecoderSees(byte[] job, int dpi)
    {
        DecodedJob expected = JobDecoder.Decode(job);
        JobRun run = Read(job);
        double pitch = 25.4 / dpi;

        List<MotionStep> rows = run.Steps.Where(s => s.Kind == MotionKind.Engrave).ToList();
        Assert.Equal(expected.Rows.Count, rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            Assert.Equal(expected.Rows[i].Pixels, rows[i].Row!.Pixels);
            Assert.Equal(expected.Rows[i].Pen, rows[i].Pen);
            Assert.Equal(expected.Rows[i].LeftToRight, rows[i].To.X > rows[i].From.X);
            Assert.Equal(expected.Rows[i].Left * pitch - JobInterpreter.TableLeftMm, Math.Min(rows[i].From.X, rows[i].To.X), 6);
            Assert.Equal(expected.Rows[i].Y * pitch, rows[i].From.Y, 6);
        }

        List<MotionStep> cuts = run.Steps.Where(s => s.Kind == MotionKind.Cut).ToList();
        Assert.Equal(expected.Cuts.Count, cuts.Count);
        for (int i = 0; i < cuts.Count; i++)
        {
            Assert.Equal(expected.Cuts[i].Pen, cuts[i].Pen);
            Assert.Equal(expected.Cuts[i].From.X * pitch - JobInterpreter.TableLeftMm, cuts[i].From.X, 6);
            Assert.Equal(expected.Cuts[i].To.Y * pitch, cuts[i].To.Y, 6);
        }
        Assert.Equal(expected.End.X * pitch - JobInterpreter.TableLeftMm, run.End.X, 6);
        Assert.Equal(expected.End.Y * pitch, run.End.Y, 6);
    }

    [Theory]
    [InlineData("captured-job.bin")]
    [InlineData("ramp-3d-p50.bin")]
    [InlineData("ramp-3d-p100.bin")]
    [InlineData("ramp-stamp-p50.bin")]
    public void Real_jobs_from_the_old_driver_read_without_a_problem(string file)
    {
        byte[] job = TestFiles.Read(file);

        SeesWhatTheDecoderSees(job, 500);
        Assert.Empty(Problems(Read(job)));
    }

    [Fact]
    public void Every_experiment_reads_without_a_problem()
    {
        foreach (Experiment experiment in ExperimentCatalog.All.Where(e => e.Number is not (18 or 22 or 24)))    // 18 starts relative, 22 has shapes, 24 is 20 MB
        {
            foreach (ExperimentStep step in experiment.Steps.Where(s => s.Build is not null))
            {
                byte[] job = step.BuildJob(new ExperimentContext(new LaserSettings(), ExperimentValues.Defaults(experiment))).Bytes;
                string setup = JobCommands.Read(job).Commands.Single(c => c.StartsWith("SC", StringComparison.Ordinal));
                SeesWhatTheDecoderSees(job, int.Parse(setup.Split(',')[1]));
                Assert.Empty(Problems(Read(job)));
            }
        }
    }

    [Fact]
    public void Moves_follow_on_from_each_other_in_place_and_time()
    {
        JobRun run = Read(TestFiles.Read(TestFiles.CapturedJob));

        for (int i = 1; i < run.Steps.Count; i++)
        {
            Assert.Equal(run.Steps[i - 1].To.X, run.Steps[i].From.X, 6);
            Assert.Equal(run.Steps[i - 1].EndSeconds, run.Steps[i].StartSeconds, 6);
        }
    }

    [Fact]
    public void A_relative_start_begins_at_home_or_at_the_head()
    {
        byte[] job = Encoding.Latin1.GetBytes($"{Setup}PU;PR500,0;SP1;PR;PD500,0;PU;PG;");

        JobRun homed = JobInterpreter.Read(job, SettingPlaces.AtPowerOn, (100, 50), new LaserBeliefs { HomesFirst = true });
        JobRun notHomed = JobInterpreter.Read(job, SettingPlaces.AtPowerOn, (100, 50), new LaserBeliefs { HomesFirst = false });

        Assert.Equal(JobInterpreter.Home.X + 25.4, homed.Steps.Single(s => s.Kind == MotionKind.Cut).From.X, 6);
        Assert.Equal(125.4, notHomed.Steps.Single(s => s.Kind == MotionKind.Cut).From.X, 6);
        Assert.Contains(notHomed.Notes, n => n.Kind == RunNoteKind.Guess && n.Text.Contains("experiment 18"));
    }

    [Theory]
    [InlineData("", "no end")]
    [InlineData("PU;", "no end")]
    [InlineData("PA500,5", "breaks off")]
    [InlineData("\x1b%Nname", "never ends")]
    [InlineData("QQ1;PG;", "Unknown command")]
    [InlineData("hello;PG;", "Unreadable data")]
    [InlineData("PRx,1;PG;", "Unreadable numbers")]
    [InlineData("PR5;PG;", "no y")]
    [InlineData("SP17;PG;", "pen 17")]
    [InlineData("FS50;PG;", "no speed")]
    [InlineData("PG;PU;", "after the end")]
    [InlineData("PA0,0;PA-900,0;PG;", "home end")]
    [InlineData("PA500,0;PD500,9000;PG;", "outside the table")]
    [InlineData("\x1b*b900W12;PG;", "breaks off")]
    [InlineData("\x1b%A;\x1b*b4W\0\x08\0\0PR64,0;PG;", "damaged")]
    [InlineData("\x1b%A;\x1b*b6W\0\x08\x08\x01\0\0PR8,0;PG;", "is followed by a move")]
    [InlineData("\x1b*b6W\0\x08\x08\x01\0\0PR64,0;PG;", "outside the engraving")]
    public void A_bad_job_is_reported_and_never_throws(string job, string expected)
    {
        Assert.Contains(Problems(Read(job)), text => text.Contains(expected));
    }

    [Fact]
    public void A_job_cut_off_anywhere_never_throws()
    {
        byte[] job = TestFiles.Read(TestFiles.CapturedJob);

        for (int length = 0; length < job.Length; length += 97) Assert.NotEmpty(Problems(Read(job[..length])));
    }
}
