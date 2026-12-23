using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Tests.Sim;

/// <summary>What each key of the panel does, by the manual and firmware 2.28 (docs/firmware/panel.md).</summary>
public class PanelTests
{
    /// <summary>Two long lines with pen 1, then one with pen 2.</summary>
    private static byte[] Job(string name = "Job")
    {
        JobWriter writer = new(500, name, [new PenSetting(100, 30), new PenSetting(200, 60)]);
        writer.CutPath(1, [new PixelPoint(1000, 1000), new PixelPoint(3000, 1000), new PixelPoint(3000, 2000)]);
        writer.CutPath(2, [new PixelPoint(1000, 3000), new PixelPoint(3000, 3000)]);
        return writer.Finish(null);
    }

    private static VirtualLaser With(params byte[][] jobs)
    {
        VirtualLaser laser = new();
        foreach (byte[] job in jobs) laser.Receive(job);
        return laser;
    }

    private static string Line(VirtualLaser laser, int line) => PanelDisplay.Read(laser)[line - 1];

    private static List<(double Speed, int Power)> Cuts(VirtualLaser laser) =>
        [.. laser.Run!.Steps.Where(s => s.Kind == MotionKind.Cut).Select(s => (s.SpeedPercent, s.PowerPercent))];

    /// <summary>Steps the FUNCTION menu to an item and presses ENTER.</summary>
    private static void Choose(VirtualLaser laser, MenuItem item)
    {
        laser.PressFunction();
        while (laser.Menu.Item != item) laser.PressFunction();
        laser.PressEnter();
    }

    /// <summary>"No matter you are using MERCURY's driver or not, you can change speed on the fly by pressing PAUSE" (the manual).</summary>
    [Fact]
    public void Speed_and_power_change_during_a_pause_for_the_pen_at_work()
    {
        VirtualLaser laser = With(Job());
        laser.PressStartStop();
        MotionStep first = laser.Run!.Steps.First(s => s.Kind == MotionKind.Cut);
        laser.Advance((first.StartSeconds + first.EndSeconds) / 2);

        laser.PressChange(PanelField.Power);
        Assert.Null(laser.Editing);                                     // not while it runs
        laser.PressPause();
        Assert.EndsWith("PAUSE", Line(laser, 4));
        laser.PressChange(PanelField.Power);
        for (int i = 0; i < 10; i++) laser.PressArrow(1);
        Assert.Equal("Power:  40%    ENTER", Line(laser, 3));
        laser.PressResume();
        Assert.True(laser.Paused);                                      // not while a number is open
        laser.PressEnter();
        laser.PressChange(PanelField.Speed);
        laser.PressArrow(1);
        laser.PressEnter();
        laser.PressResume();

        Assert.Equal([(10.0, 30), (11.0, 40), (20.0, 60)], Cuts(laser));
        laser.FinishNow();
        laser.PressStartStop();
        Assert.Equal([(10.0, 30), (10.0, 30), (20.0, 60)], Cuts(laser)); // the job brings its own again
    }

    [Fact]
    public void A_doubled_power_after_a_pause_follows_the_belief()
    {
        VirtualLaser laser = With(Job());
        laser.Beliefs = laser.Beliefs with { PausedPowerDoubles = true };
        laser.PressStartStop();
        laser.Advance(0.1);
        laser.PressPause();
        while (laser.Current!.Kind != MotionKind.Cut)
        {
            laser.PressResume();
            laser.Advance(0.01);
            laser.PressPause();
        }
        laser.PressChange(PanelField.Power);
        laser.PressEnter();

        Assert.Equal([30, 60, 60], Cuts(laser).Select(cut => cut.Power));
    }

    [Fact]
    public void While_stopped_speed_and_power_only_change_the_panels_own_setup()
    {
        VirtualLaser laser = With(Job(), Encoding.ASCII.GetBytes("IN;SP1;PA1000,1000;PD2000,1000;PU;PG;"));
        laser.PressChange(PanelField.Speed);
        Assert.Equal("Speed: 50.0%", Line(laser, 2));
        laser.PressArrow(-1);
        laser.PressEnter();
        laser.PressChange(PanelField.Power);
        laser.PressArrow(1);
        laser.PressEscape();                                            // not entered
        Assert.Equal(new PenSetting(490, 50), laser.Setups[0]);

        laser.PressStartStop();
        Assert.Equal([(49.0, 50)], Cuts(laser));                        // a job from another program uses it
        laser.FinishNow();
        laser.PressNextFile();
        laser.PressStartStop();
        Assert.Equal([(10.0, 30), (10.0, 30), (20.0, 60)], Cuts(laser)); // one like ours does not
    }

    [Fact]
    public void Speed_goes_by_tenths_below_3_percent()
    {
        VirtualLaser laser = new();
        laser.PressChange(PanelField.Speed);
        for (int i = 0; i < 48; i++) laser.PressArrow(-1);
        Assert.Equal(29, laser.EditedSetting.SpeedTenths);
        laser.PressArrow(1);
        laser.PressArrow(1);
        Assert.Equal(40, laser.EditedSetting.SpeedTenths);
    }

    [Fact]
    public void The_function_key_steps_through_the_menu_in_the_manuals_order()
    {
        VirtualLaser laser = new();
        List<MenuItem> seen = [];
        laser.PressFunction();
        Assert.Equal(["Set memory buffer ?", "Yes: ENTER", "End operation: ESC", "Z init/AF position?"], PanelDisplay.Read(laser));
        while (laser.Menu.Item is MenuItem item)
        {
            seen.Add(item);
            Assert.All(PanelDisplay.Read(laser), line => Assert.True(line.Length <= PanelDisplay.Width));
            laser.PressFunction();
        }
        Assert.Equal(Enum.GetValues<MenuItem>(), seen);

        Choose(laser, MenuItem.Lens);
        Assert.Equal("2.0inch (50.8mm)", Line(laser, 1));
        laser.PressArrow(-1);
        laser.PressEnter();
        Assert.Equal("2.5inch (63.5mm)", laser.Menu.Chosen(MenuItem.Lens));
        Assert.Equal(MenuItem.PowerRamp, laser.Menu.Item);              // ENTER goes on to the next question
        laser.PressEscape();
        Assert.Null(laser.Menu.Item);
    }

    [Fact]
    public void Delete_all_files_asks_twice()
    {
        VirtualLaser laser = With(Job("One"), Job("Two"));
        Choose(laser, MenuItem.DeleteAll);
        Assert.Equal("Are you sure ?", Line(laser, 1));
        Assert.Equal(2, laser.Jobs.Count);
        laser.PressEnter();
        Assert.Empty(laser.Jobs);
    }

    [Fact]
    public void In_single_file_mode_a_job_runs_as_it_arrives()
    {
        VirtualLaser laser = new();
        Choose(laser, MenuItem.MemoryBuffer);
        laser.PressArrow(-1);
        laser.PressEnter();
        laser.PressEscape();
        laser.Receive(Job("Early"));
        Assert.Equal(LaserState.Ready, laser.State);                    // stopped: the print server holds it

        laser.PressStartStop();
        Assert.Equal("Early", laser.Run!.Name);
        laser.Receive(Job("Next"));
        double both = laser.Run.Seconds;
        laser.FinishNow();
        Assert.Equal("Next", laser.Run!.Name);
        Assert.True(both > 0);
        laser.FinishNow();
        Assert.Equal(LaserState.Listening, laser.State);
        Assert.Empty(laser.Jobs);                                       // nothing is kept to run again
        laser.PressStartStop();
        Assert.Equal(LaserState.Ready, laser.State);
    }

    [Fact]
    public void The_table_keys_move_the_table_and_the_arrows_the_head()
    {
        VirtualLaser laser = new();
        Assert.False(laser.Focused);
        laser.PressAutoFocus();
        Assert.Equal((0, true), (laser.TableMm, laser.Focused));
        laser.PressTable(1);
        Assert.EndsWith("-1.0 mm", Line(laser, 4));                     // above focus is negative (the manual)
        laser.PressEscape();                                            // only closes the screen
        Assert.Equal(JobInterpreter.Home, laser.Head);

        laser.PressRight();
        laser.PressArrow(-1);
        Assert.Equal(JobInterpreter.Home.X + 1, laser.Head.X, 6);
        Assert.Equal(1, laser.Head.Y, 6);
    }

    [Fact]
    public void Most_keys_do_nothing_while_a_job_runs()
    {
        VirtualLaser laser = With(Job("One"), Job("Two"));
        laser.PressStartStop();
        laser.Advance(0.2);
        Point2 head = laser.Head;
        laser.PressFunction();
        laser.PressNextFile();
        laser.PressDelete();
        laser.PressDelete();
        laser.PressAutoFocus();
        laser.PressTable(1);
        laser.PressArrow(1);
        laser.PressRight();
        laser.PressRedBeam();

        Assert.Equal(LaserState.Running, laser.State);
        Assert.Equal((1, 2, head, false), (laser.Selected, laser.Jobs.Count, laser.Head, laser.RedBeam));
        Assert.Null(laser.Menu.Item);
    }

    [Fact]
    public void After_a_job_the_screen_says_stop_and_how_long_it_took()
    {
        VirtualLaser laser = With(Job());
        laser.PressStartStop();
        laser.FinishNow();

        Assert.StartsWith("Speed: 10.0%00:00:", Line(laser, 2));
        Assert.Equal("Power:  30%     STOP", Line(laser, 3));
    }

    [Theory]
    [InlineData(5, "Speed:  0.5%")]
    [InlineData(94, "Speed:  9.4%")]
    [InlineData(234, "Speed: 23.0%")]
    [InlineData(1000, "Speed:100.0%")]
    public void A_waiting_job_loses_the_last_digit_of_some_speeds(int tenths, string shown)
    {
        JobWriter writer = new(500, "Digits", [new PenSetting(tenths, 30)]);
        writer.CutPath(1, [new PixelPoint(1000, 1000), new PixelPoint(1100, 1000)]);

        Assert.Equal(shown, Line(With(writer.Finish(null)), 2));
    }

    /// <summary>In multiple file mode a job counts only once its last bytes are ";PG;".</summary>
    [Fact]
    public void A_job_with_no_end_sticks_to_the_next_one()
    {
        byte[] job = Job("Cut off");
        List<RunNote> log = [];
        VirtualLaser laser = new();
        laser.Noted += log.Add;
        laser.Receive(job[..^3]);
        Assert.Empty(laser.Jobs);
        Assert.Contains(log, n => n.Kind == RunNoteKind.Problem && n.Text.Contains("waiting for the rest"));

        laser.Receive(Job("After"));
        Assert.Equal("Cut off", Assert.Single(laser.Jobs).Name);
    }

    [Fact]
    public void A_job_too_big_for_the_memory_is_lost()
    {
        byte[] big = new byte[VirtualLaser.MemoryBytes + 1];
        ";PG;"u8.CopyTo(big.AsSpan(big.Length - 4));
        VirtualLaser laser = With(big);

        Assert.Empty(laser.Jobs);
        Assert.Equal("Not a complete file", Line(laser, 1));
    }
}
