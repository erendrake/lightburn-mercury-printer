using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Tests.Sim;

/// <summary>The simulator against what was read in firmware 2.28 (docs/firmware/), and against the wood where there is any.</summary>
public class FirmwareTests
{
    private const string Pens16 = "VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;" +
                                  "VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;VS100;FS30;";

    private static int Px(double mm) => (int)Math.Round(mm * 500 / 25.4);

    private static JobRun Read(byte[] job, LaserBeliefs? beliefs = null) =>
        JobInterpreter.Read(job, SettingPlaces.AtPowerOn, JobInterpreter.Home, beliefs ?? new LaserBeliefs());

    private static JobRun Read(string commands, LaserBeliefs? beliefs = null) =>
        Read(Encoding.Latin1.GetBytes($"\x1b%NTest\x1bIN;{Pens16}SC0,500,0,500;\x1b*t500R;{commands}PU;PG;"), beliefs);

    private static List<MotionStep> Cuts(JobRun run) => [.. run.Steps.Where(s => s.Kind == MotionKind.Cut)];

    private static byte[] Square(PenSetting pen, double sideMm)
    {
        JobWriter writer = new(500, "Square", [pen]);
        int at = Px(100), side = Px(sideMm);
        writer.CutPath(1, [new PixelPoint(at, at), new PixelPoint(at + side, at), new PixelPoint(at + side, at + side), new PixelPoint(at, at + side), new PixelPoint(at, at)]);
        return writer.Finish(null);
    }

    private static VirtualLaser After(byte[] job, LaserBeliefs? beliefs = null)
    {
        VirtualLaser laser = new() { Beliefs = beliefs ?? new LaserBeliefs() };
        laser.Receive(job);
        laser.PressStartStop();
        laser.FinishNow();
        return laser;
    }

    [Theory]
    [InlineData(1000, false, 1050)]
    [InlineData(500, false, 524)]
    [InlineData(100, false, 91.8)]
    [InlineData(30, false, 16.0)]
    [InlineData(10, false, 5.3)]                                        // below 3%: about half of what was asked
    [InlineData(1000, true, 1040)]
    [InlineData(100, true, 86.3)]
    [InlineData(10, true, 15.6)]                                        // engraving goes no slower than 3%
    public void Real_speeds_are_the_firmwares(int tenths, bool engraving, double expected)
    {
        Assert.Equal(expected, MotionPlanner.RealSpeed(tenths, engraving), expected * 0.02);
    }

    /// <summary>
    /// Experiment 27 version 2, 2026-12-22: on 8 mm squares the speeds 10, 50 and 90 came out nearly
    /// alike. Lines speed up so gently that all three make the same movement.
    /// </summary>
    [Fact]
    public void On_a_small_square_a_higher_speed_changes_nothing()
    {
        // How much was burned, before it is turned into a darkness that cannot pass black.
        static double Burned(int speedTenths, double xMm, bool ramp = false) => -Math.Log(1 -
            After(Square(new PenSetting(speedTenths, 20), 8), new LaserBeliefs { PowerFollowsSpeed = ramp }).Material.DarknessAt(xMm, 100));

        double middle = Burned(500, 104);
        Assert.Equal(middle, Burned(900, 104), 6);
        Assert.InRange(Burned(100, 104) / middle, 0.9, 1.1);
        Assert.InRange(Burned(500, 100.6) / middle, 1.5, 4);            // darker toward the corners, as in Chris's photo
        Assert.InRange(Burned(30, 104) / middle, 4, 7);
        Assert.InRange(Burned(900, 104, ramp: true) / middle, 0.05, 0.2);       // the ramp would make it much weaker, which the wood does not show
    }

    [Fact]
    public void Curves_made_of_short_pieces_are_slow()
    {
        JobWriter writer = new(500, "Curve", [new PenSetting(500, 30)]);
        writer.CutPath(1, [.. Enumerable.Range(0, 91).Select(i => new PixelPoint(
            Px(100 + 10 * Math.Cos(i * Math.PI / 45)), Px(100 + 10 * Math.Sin(i * Math.PI / 45))))]);
        List<MotionStep> cuts = Cuts(Read(writer.Finish(null)));

        double seconds = cuts[^1].EndSeconds - cuts[0].StartSeconds;
        Assert.InRange(cuts.Sum(c => c.Length) / seconds, 15, 80);
        Assert.All(cuts, cut => Assert.True(cut.Profile!.PeakSpeed >= cut.Profile.EndSpeed));
    }

    [Fact]
    public void Lines_after_engraving_run_at_50_percent_until_a_pen_is_selected()
    {
        JobWriter writer = new(500, "Same pen", [new PenSetting(100, 30), new PenSetting(200, 30)]);
        writer.FillRect(1, 1000, 1000, 100, 50);
        writer.CutPath(1, [new PixelPoint(1000, 1200), new PixelPoint(1500, 1200)]);
        writer.CutPath(2, [new PixelPoint(1000, 1300), new PixelPoint(1500, 1300)]);
        byte[] job = writer.Finish(null);

        JobRun run = Read(job);
        Assert.Equal([50.0, 20.0], Cuts(run).Select(c => c.SpeedPercent));
        Assert.Contains(run.Notes, n => n.Kind == RunNoteKind.Guess && n.Text.Contains("no pen selected"));
        Assert.Equal([10.0, 20.0], Cuts(Read(job, new LaserBeliefs { EngravingEndResetsSpeed = false })).Select(c => c.SpeedPercent));
    }

    [Fact]
    public void Speeds_and_powers_fill_places_of_their_own()
    {
        JobRun run = Read("VS0;FS50;SP1;PA1000,1000;PD1500,1000;");

        Assert.Equal((1, 2), (run.PlacesAtEnd.NextSpeedPlace, run.PlacesAtEnd.NextPowerPlace));
        Assert.Contains(run.Notes, n => n.Kind == RunNoteKind.Problem && n.Text.Contains("refused"));
        Assert.Contains(run.Notes, n => n.Kind == RunNoteKind.Problem && n.Text.Contains("out of step"));
        Assert.Equal((10.0, 50), (Cuts(run).Single().SpeedPercent, Cuts(run).Single().PowerPercent));
    }

    [Fact]
    public void A_circle_ends_at_its_centre_and_with_the_pen_down_burns_a_line_there()
    {
        JobRun up = Read("SP1;PA2000,2000;CI500;"), down = Read("SP1;PA2000,2000;PD;CI500;");
        double radius = 500 * 25.4 / 500;

        Assert.Equal(72, Cuts(up).Count);
        Point2 centre = up.End;
        Assert.All(Cuts(up), cut => Assert.Equal(radius, Math.Sqrt(Math.Pow(cut.From.X - centre.X, 2) + Math.Pow(cut.From.Y - centre.Y, 2)), 6));
        Assert.Equal(73, Cuts(down).Count);
        Assert.Contains(down.Notes, n => n.Text.Contains("rim to its centre"));
        Assert.Empty(Cuts(Read("SP1;PA2000,2000;CI500;", new LaserBeliefs { KnowsShapes = false })));
    }

    [Fact]
    public void Arcs_boxes_and_wedges_end_where_the_firmware_leaves_them()
    {
        static Point2 End(string shape) => Read($"SP1;PA2000,2000;PD;{shape}").End;
        static Point2 At(double x, double y) => new(x * 0.0508 - JobInterpreter.TableLeftMm, y * 0.0508);
        static void Same(Point2 expected, Point2 actual)
        {
            Assert.Equal(expected.X, actual.X, 6);
            Assert.Equal(expected.Y, actual.Y, 6);
        }

        Same(At(2500, 1500), End("AA2500,2000,90;"));
        Same(At(2500, 1500), End("AR500,0,90;"));
        Same(At(2000, 2000), End("ER300,200;"));
        Same(At(2000, 2000), End("EW300,0,90;"));
        Assert.Contains(Read("SP1;PA2000,2000;PD;BZ1,2,3,4,5,6;").Notes, n => n.Text.Contains("does not have it"));
    }

    /// <summary>
    /// Experiment 28 once came out with everything after one row 71.7 mm to the side, and fine when
    /// sent again. In firmware 2.28 one byte lost inside a row does that: the row swallows the start
    /// of the move after it.
    /// </summary>
    [Fact]
    public void One_byte_lost_in_a_row_moves_the_rest_one_row_width()
    {
        JobWriter writer = new(500, "Lost", [new PenSetting(500, 30)]);
        writer.FillRect(1, Px(100), Px(100), Px(50), 10);
        byte[] job = writer.Finish(null);
        string text = Encoding.Latin1.GetString(job);
        int row = text.IndexOf("\0\0PR-", StringComparison.Ordinal);
        byte[] lost = [.. job[..(row - 3)], .. job[(row - 2)..]];

        JobRun right = Read(job), wrong = Read(lost);
        double width = right.Steps.First(s => s.Kind == MotionKind.Engrave).Length;
        Assert.Equal(right.End.X + width, wrong.End.X, 6);
        Assert.Equal(right.End.Y, wrong.End.Y, 6);
    }

    [Theory]
    [InlineData(200, false)]                                            // on the manual's list
    [InlineData(400, true)]
    public void A_resolution_the_laser_does_not_have_is_pointed_out(int dpi, bool noted)
    {
        Assert.Equal(noted, Read($"\x1b*t{dpi}R;").Notes.Any(n => n.Text.Contains($"no {dpi} DPI")));
    }
}
