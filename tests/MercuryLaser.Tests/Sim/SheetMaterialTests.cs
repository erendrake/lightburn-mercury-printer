using MercuryLaser.Configuration;
using MercuryLaser.Experiments;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Burning;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Tests.Sim;

/// <summary>What the simulator says about cutting, held against what happened on the real laser.</summary>
public class SheetMaterialTests
{
    private const int Dpi = 500;

    private static VirtualLaser After(byte[] job, List<RunNote>? log = null)
    {
        VirtualLaser laser = new();
        if (log is not null) laser.Noted += log.Add;
        laser.Receive(job);
        laser.PressStartStop();
        laser.FinishNow();
        return laser;
    }

    private static CutVerdict? CutAt(VirtualLaser laser, double xMm, double yMm) =>
        laser.Material.CutAt((int)(xMm / BurnMap.CellMm), (int)(yMm / BurnMap.CellMm), laser.Sheet);

    private static int Px(double mm) => (int)Math.Round(mm * Dpi / 25.4);

    /// <summary>One line from 50 to 70 mm across, 50 mm down.</summary>
    private static byte[] Line(int speedTenths, int power, int passes = 1)
    {
        JobWriter writer = new(Dpi, "Line", [new PenSetting(speedTenths, power)]);
        for (int i = 0; i < passes; i++) writer.CutPath(1, [new PixelPoint(Px(50), Px(50)), new PixelPoint(Px(70), Px(50))]);
        return writer.Finish(null);
    }

    /// <summary>
    /// Experiment 9 on 3 mm Baltic birch with its default numbers: all five squares dropped out
    /// by themselves (Chris, 2026-12-23).
    /// </summary>
    [Fact]
    public void Experiment_9_cuts_out_all_five_squares()
    {
        Experiment experiment = ExperimentCatalog.All.Single(e => e.Number == 9);
        ExperimentStep step = experiment.Steps.Single(s => s.Build is not null);
        byte[] job = step.BuildJob(new ExperimentContext(new LaserSettings(), ExperimentValues.Defaults(experiment))).Bytes;
        List<RunNote> log = [];
        VirtualLaser laser = After(job, log);

        List<MotionStep> cuts = JobInterpreter.Read(job, SettingPlaces.AtPowerOn, JobInterpreter.Home, new LaserBeliefs())
            .Steps.Where(s => s.Kind == MotionKind.Cut).ToList();
        Assert.Equal([1, 2, 3, 4, 5], cuts.Select(c => c.Pen).Distinct().Order());
        Assert.All(cuts, cut =>
        {
            Point2 middle = cut.PointAt(cut.Length / 2);
            Assert.Equal(CutVerdict.CutsThrough, CutAt(laser, middle.X, middle.Y));
        });
        RunNote verdict = Assert.Single(log, note => note.Text.Contains("cuts through:"));
        Assert.Equal(RunNoteKind.Info, verdict.Kind);
    }

    /// <summary>
    /// Experiment 27 version 2, steps 2 to 7: 81 outlines on the same wood with the same focus as
    /// experiment 9, run 2026-12-22. None cut through (Chris, 2026-12-23).
    /// </summary>
    [Fact]
    public void Experiment_27s_outlines_cut_nothing_out()
    {
        Experiment experiment = ExperimentCatalog.All.Single(e => e.Number == 27);
        ExperimentValues asRun = new(experiment, new Dictionary<string, IReadOnlyList<double>> { ["squareMm"] = [8], ["gapMm"] = [3] });
        ExperimentContext context = new(new LaserSettings(), asRun);
        int squares = 0;
        foreach (ExperimentStep step in experiment.Steps.Skip(1))
        {
            byte[] job = step.BuildJob(context).Bytes;
            VirtualLaser laser = After(job);
            foreach (MotionStep side in JobInterpreter.Read(job, SettingPlaces.AtPowerOn, JobInterpreter.Home, new LaserBeliefs())
                         .Steps.Where(s => s.Kind == MotionKind.Cut && Math.Abs(s.Length - 8) < 0.1))
            {
                Point2 middle = side.PointAt(side.Length / 2);
                Assert.Equal(CutVerdict.MarksOnly, CutAt(laser, middle.X, middle.Y));
                squares++;
            }
        }
        Assert.Equal(81 * 4, squares);
    }

    [Theory]
    [InlineData(30, 100, CutVerdict.CutsThrough)]                       // experiment 9's fastest
    [InlineData(31, 100, CutVerdict.NotSure)]                           // a hair faster has not been tried
    [InlineData(100, 90, CutVerdict.MarksOnly)]                         // experiment 27's strongest
    [InlineData(100, 91, CutVerdict.NotSure)]
    public void Only_what_was_tested_counts_as_known(int speedTenths, int power, CutVerdict expected)
    {
        Assert.Equal(expected, CutAt(After(Line(speedTenths, power)), 60, 50));
    }

    [Fact]
    public void Passes_adding_up_are_never_taken_as_a_cut()
    {
        Assert.Equal(CutVerdict.NotSure, CutAt(After(Line(100, 90, passes: 2)), 60, 50));
        Assert.Equal(CutVerdict.NotSure, CutAt(After(Line(94, 80, passes: 10)), 60, 50));
    }

    [Fact]
    public void The_steps_time_is_cut_into_do_not_make_more_passes()
    {
        VirtualLaser laser = new();
        laser.Receive(Line(100, 90));
        laser.PressStartStop();
        while (laser.State == LaserState.Running) laser.Advance(0.0007);

        Assert.Equal(CutVerdict.MarksOnly, CutAt(laser, 60, 50));
    }

    [Fact]
    public void A_sheet_nothing_is_known_about_is_not_judged()
    {
        VirtualLaser laser = After(Line(30, 100));
        laser.Sheet = SheetMaterial.Unknown;

        Assert.Null(CutAt(laser, 60, 50));
        Assert.True(laser.Material.DarknessAt(60, 50) > 0);
    }

    [Fact]
    public void Engraving_is_not_judged_as_a_cut()
    {
        JobWriter writer = new(Dpi, "Fill", [new PenSetting(10, 100)]);
        writer.FillRect(1, Px(100), Px(100), Px(20), Px(20));

        Assert.Null(CutAt(After(writer.Finish(null)), 110, 110));
    }
}
