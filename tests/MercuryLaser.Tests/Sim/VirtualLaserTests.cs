using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Tests.Sim;

public class VirtualLaserTests
{
    private const int Dpi = 500;

    private static int Px(double mm) => (int)Math.Round(mm * Dpi / 25.4);

    /// <summary>A job with one 20 mm line per pen, 10 mm apart, starting 50 mm from the left and the back.</summary>
    private static byte[] Lines(string name, params PenSetting[] pens)
    {
        JobWriter writer = new(Dpi, name, pens);
        for (int i = 0; i < pens.Length; i++)
        {
            int y = Px(50 + 10 * i);
            writer.CutPath(i + 1, [new PixelPoint(Px(50), y), new PixelPoint(Px(70), y)]);
        }
        return writer.Finish(null);
    }

    private static byte[] Square(string name, PenSetting pen, int copies = 1)
    {
        JobWriter writer = new(Dpi, name, [pen]);
        for (int i = 0; i < copies; i++) writer.FillRect(1, Px(100), Px(100), Px(20), Px(20));
        return writer.Finish(null);
    }

    private static VirtualLaser After(params byte[][] jobs)
    {
        VirtualLaser laser = new();
        foreach (byte[] job in jobs) RunOn(laser, job);
        return laser;
    }

    private static void RunOn(VirtualLaser laser, byte[] job)
    {
        laser.Receive(job);
        laser.PressStart();
        laser.FinishNow();
    }

    [Fact]
    public void A_job_waits_for_start()
    {
        VirtualLaser laser = new();
        laser.Receive(Square("Waits", new PenSetting(500, 50)));
        laser.Advance(1000);

        Assert.Equal(LaserState.Ready, laser.State);
        Assert.Equal(0, laser.Material.DarknessAt(110, 110));
        Assert.Equal("File:#  1 Waits", PanelDisplay.Read(laser)[0]);
    }

    [Fact]
    public void A_fill_burns_where_it_was_aimed_and_evenly()
    {
        VirtualLaser laser = After(Square("Fill", new PenSetting(500, 40)));

        double middle = laser.Material.DarknessAt(110, 110);
        Assert.InRange(middle, 0.4, 0.8);
        for (double at = 101; at < 119; at += 0.3) Assert.Equal(middle, laser.Material.DarknessAt(at, at), 3);
        Assert.Equal(0, laser.Material.DarknessAt(99, 110));
        Assert.Equal(0, laser.Material.DarknessAt(121, 110));
        Assert.Equal(0, laser.Material.DarknessAt(110, 99));
        Assert.Equal(0, laser.Material.DarknessAt(110, 121));
        Assert.Equal(1, laser.Material.PenAt((int)(110 / 0.254), (int)(110 / 0.254)));
    }

    [Fact]
    public void The_steps_time_is_cut_into_do_not_change_the_result()
    {
        byte[] job = Square("Fill", new PenSetting(500, 40));
        VirtualLaser atOnce = After(job);
        VirtualLaser bit = new();
        bit.Receive(job);
        bit.PressStart();
        while (bit.State == LaserState.Running) bit.Advance(0.0137);

        for (double at = 99; at < 121; at += 0.2)
            Assert.Equal(atOnce.Material.DarknessAt(at, 110), bit.Material.DarknessAt(at, 110), 4);
        Assert.Equal(atOnce.Head, bit.Head);
    }

    [Fact]
    public void Going_over_it_again_burns_darker_and_more_power_burns_darker()
    {
        double once = After(Square("A", new PenSetting(500, 20))).Material.DarknessAt(110, 110);
        double twice = After(Square("A", new PenSetting(500, 20), copies: 2)).Material.DarknessAt(110, 110);
        double harder = After(Square("A", new PenSetting(500, 60))).Material.DarknessAt(110, 110);

        Assert.True(twice > once);
        Assert.True(harder > twice);
    }

    /// <summary>
    /// 2026-12-19: experiment 20 sent 17 pairs, and experiment 4 straight after it came out with
    /// outline 1 dark, 2 nearly blank and 3 to 5 rising. A restart put it right (docs/testing.md).
    /// </summary>
    [Fact]
    public void A_17th_pair_moves_the_next_jobs_settings_until_a_restart()
    {
        PenSetting[] pens = [new(100, 10), new(100, 25), new(100, 40), new(100, 55), new(100, 70)];
        byte[] experiment4 = Lines("E4", pens);
        string seventeenPairs = string.Concat(Enumerable.Repeat("VS100;FS30;", 16)) + "VS100;FS90;";
        byte[] experiment20 = Encoding.Latin1.GetBytes($"\x1b%NE20\x1bIN;{seventeenPairs}RS65535;PG;");

        VirtualLaser laser = After(experiment20);
        Assert.Equal(90, laser.Places[1].PowerPercent);

        laser.Receive(experiment4);
        laser.PressStart();
        List<MotionStep> cuts = laser.Run!.Steps.Where(s => s.Kind == MotionKind.Cut).ToList();
        Assert.Equal([90, 10, 25, 40, 55], cuts.Select(c => c.PowerPercent));
        Assert.Equal([50.0, 10, 10, 10, 10], cuts.Select(c => c.SpeedPercent));
        Assert.Contains(laser.Run.Notes, n => n.Text.Contains("place 2"));

        laser.SwitchPower();
        laser.SwitchPower();
        laser.Receive(experiment4);
        laser.PressStart();
        Assert.Equal([10, 25, 40, 55, 70], laser.Run!.Steps.Where(s => s.Kind == MotionKind.Cut).Select(c => c.PowerPercent));
    }

    [Fact]
    public void Power_0_keeps_the_old_power_only_while_that_is_believed()
    {
        byte[] burns = Lines("Burns", new PenSetting(100, 50)), zero = Lines("Zero", new PenSetting(100, 0));

        VirtualLaser keeps = After(burns);
        keeps.Material.Clear();
        List<RunNote> log = [];
        keeps.Noted += log.Add;
        RunOn(keeps, zero);
        Assert.True(keeps.Material.DarknessAt(60, 50) > 0);
        Assert.Contains(log, n => n.Kind == RunNoteKind.Guess && n.Text.Contains("experiment 3"));

        VirtualLaser off = After(burns);
        off.Material.Clear();
        off.Beliefs = off.Beliefs with { ZeroPowerKeepsLast = false };
        RunOn(off, zero);
        Assert.Equal(0, off.Material.DarknessAt(60, 50));
    }

    /// <summary>
    /// 2026-12-21, experiment 27 version 1: 16 squares, new settings, 16 more. The first 6 of each set
    /// fit their own settings, the rest the next set's. One square before the new settings came
    /// out right (experiment 19 version 2).
    /// </summary>
    [Theory]
    [InlineData(16, 6)]
    [InlineData(1, 1)]
    public void Settings_sent_partway_reach_shapes_not_drawn_yet(int shapesBefore, int right)
    {
        JobWriter writer = new(Dpi, "Partway", [.. Enumerable.Repeat(new PenSetting(100, 20), 16)]);
        void Shapes(int count, int y)
        {
            for (int i = 0; i < count; i++) writer.CutPath(i + 1, [new PixelPoint(Px(50 + 5 * i), y), new PixelPoint(Px(53 + 5 * i), y)]);
        }
        Shapes(shapesBefore, 1000);
        writer.RedefinePens([.. Enumerable.Repeat(new PenSetting(100, 70), 16)]);
        Shapes(16, 2000);
        byte[] job = writer.Finish(null);

        static IEnumerable<int> Powers(byte[] job, bool readsAhead) => JobInterpreter
            .Read(job, SettingPlaces.AtPowerOn, JobInterpreter.Home, new LaserBeliefs { ReadsAhead = readsAhead })
            .Steps.Where(s => s.Kind == MotionKind.Cut).Select(s => s.PowerPercent);

        Assert.Equal([.. Enumerable.Repeat(20, right), .. Enumerable.Repeat(70, shapesBefore - right + 16)], Powers(job, readsAhead: true));
        Assert.Equal([.. Enumerable.Repeat(20, shapesBefore), .. Enumerable.Repeat(70, 16)], Powers(job, readsAhead: false));
    }

    [Fact]
    public void Gray_levels_follow_the_belief_about_the_pens_power()
    {
        GrayBitmap picture = new(Px(20), Px(20));
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++) picture[x, y] = 100;
        }
        JobWriter writer = new(Dpi, "Gray", [new PenSetting(500, 50)]);
        writer.EngraveGray(1, Px(100), Px(100), picture);
        byte[] job = writer.Finish(null);

        double ownPower = After(job).Material.DarknessAt(110, 110);
        VirtualLaser share = new() { Beliefs = new LaserBeliefs { GrayIsShareOfPen = true } };
        RunOn(share, job);

        Assert.True(share.Material.DarknessAt(110, 110) < ownPower);
    }

    [Fact]
    public void Where_the_last_job_left_the_head_is_not_held_against_the_next_one()
    {
        VirtualLaser laser = After(Encoding.Latin1.GetBytes("\x1b%NParks\x1bIN;PA13000,10;PG;"));
        List<RunNote> log = [];
        laser.Noted += log.Add;
        RunOn(laser, Square("Next", new PenSetting(500, 40)));

        Assert.All(log, note => Assert.Equal(RunNoteKind.Info, note.Kind));
    }

    [Fact]
    public void Stop_leaves_the_rest_unburned_and_the_job_in_memory()
    {
        VirtualLaser laser = new();
        laser.Receive(Square("Stopped", new PenSetting(500, 50)));
        laser.PressStart();
        laser.Advance(laser.Run!.Seconds / 2);
        Point2 head = laser.Head;
        laser.PressStop();
        laser.Advance(1000);

        Assert.Equal(LaserState.Ready, laser.State);
        Assert.Equal(head, laser.Head);
        Assert.True(laser.Material.DarknessAt(110, 102) > 0);
        Assert.Equal(0, laser.Material.DarknessAt(110, 118));
        Assert.Single(laser.Jobs);
    }

    [Fact]
    public void Next_file_goes_round_and_delete_takes_a_job_out()
    {
        VirtualLaser laser = new();
        laser.Receive(Square("One", new PenSetting(500, 50)));
        laser.Receive(Square("Two", new PenSetting(500, 50)));
        Assert.Equal(1, laser.Selected);

        laser.PressNextFile();
        Assert.Equal(0, laser.Selected);
        laser.PressNextFile();
        Assert.Equal(1, laser.Selected);
        laser.PressNextFile();
        laser.PressDelete();
        Assert.Equal("Two", Assert.Single(laser.Jobs).Name);
        laser.PressDelete();
        laser.PressStart();
        Assert.Equal(LaserState.Ready, laser.State);
        Assert.Equal(-1, laser.Selected);
    }

    [Fact]
    public void Switched_off_it_forgets_its_jobs_and_takes_no_more()
    {
        VirtualLaser laser = new();
        laser.Receive(Square("Gone", new PenSetting(500, 50)));
        laser.SwitchPower();
        laser.Receive(Square("Lost", new PenSetting(500, 50)));

        Assert.Empty(laser.Jobs);
        Assert.All(PanelDisplay.Read(laser), line => Assert.Equal("", line));
    }

    [Fact]
    public void The_panel_shows_the_speed_the_way_the_real_one_does()
    {
        VirtualLaser laser = new();
        laser.Receive(Lines(new string('N', 60), new PenSetting(100, 30)));
        laser.PressStart();
        MotionStep cut = laser.Run!.Steps.First(s => s.Kind == MotionKind.Cut);
        laser.Advance((cut.StartSeconds + cut.EndSeconds) / 2);

        IReadOnlyList<string> lines = PanelDisplay.Read(laser);
        Assert.Equal(PanelDisplay.Lines, lines.Count);
        Assert.All(lines, line => Assert.True(line.Length <= PanelDisplay.Width));
        Assert.Contains("Speed: 10.0%", lines);
        Assert.Contains("Power:  30%", lines);
    }

    /// <summary>Letter for letter from the photo of dad's panel, 2026-12-23.</summary>
    [Fact]
    public void A_waiting_job_looks_as_it_does_on_the_real_screen()
    {
        JobWriter writer = new(250, "Test_3mm-2", [new PenSetting(650, 40)]);
        writer.FillRect(1, 1000, 1000, 100, 100);
        VirtualLaser laser = new();
        Assert.Equal("  Firmware V1.42", PanelDisplay.Read(laser)[1]);
        laser.Receive(writer.Finish(null));

        Assert.Equal(["File:#  1 Test_3mm-2", "Speed: 65.0%", "Power:  40% PPI:Auto", "DPI:  250 Copies   0"], PanelDisplay.Read(laser));
    }

    [Theory]
    [InlineData(true, 200)]
    [InlineData(false, 300)]
    public void The_screen_shows_the_pen_it_is_believed_to_show(bool firstUsed, int speedTenths)
    {
        JobWriter writer = new(Dpi, "Pens", [new PenSetting(300, 10), new PenSetting(200, 20)]);
        writer.CutPath(2, [new PixelPoint(1000, 1000), new PixelPoint(1200, 1000)]);
        VirtualLaser laser = new() { Beliefs = new LaserBeliefs { ScreenShowsFirstPenUsed = firstUsed } };
        laser.Receive(writer.Finish(null));

        Assert.Equal(speedTenths, laser.OnScreen.SpeedTenths);
    }

    private static List<(double Speed, int Power)> Cuts(VirtualLaser laser)
    {
        laser.PressStartStop();
        List<(double, int)> cuts = laser.Run!.Steps.Where(s => s.Kind == MotionKind.Cut).Select(s => (s.SpeedPercent, s.PowerPercent)).ToList();
        laser.FinishNow();
        return cuts;
    }

    [Fact]
    public void A_panel_change_follows_what_is_believed_about_it()
    {
        byte[] job = Lines("Change", new PenSetting(100, 30), new PenSetting(200, 60));
        VirtualLaser laser = new();
        laser.Receive(job);
        laser.PressChange(PanelField.Speed);
        laser.PressArrow(1);
        laser.PressEnter();
        Assert.Equal([(11.0, 30), (11.0, 60)], Cuts(laser));
        Assert.Equal([(11.0, 30), (11.0, 60)], Cuts(laser));            // the same job again keeps it
        laser.Receive(job);
        Assert.Equal([(10.0, 30), (20.0, 60)], Cuts(laser));

        laser.Beliefs = new LaserBeliefs { PanelChangesEveryPen = false, PanelChangeStays = true };
        laser.PressChange(PanelField.Power);
        laser.PressArrow(-1);
        laser.PressEnter();
        Assert.Equal([(10.0, 29), (20.0, 60)], Cuts(laser));
        laser.Receive(job);
        Assert.Equal([(10.0, 29), (20.0, 60)], Cuts(laser));
    }

    [Fact]
    public void Esc_and_start_drop_a_change_that_was_not_entered()
    {
        VirtualLaser laser = new();
        laser.Receive(Lines("Drop", new PenSetting(100, 30)));
        laser.PressChange(PanelField.Power);
        laser.PressArrow(1);
        Assert.Equal(31, laser.OnScreen.PowerPercent);
        laser.PressEscape();
        Assert.Equal(30, laser.OnScreen.PowerPercent);
        laser.PressChange(PanelField.Power);
        laser.PressArrow(1);
        Assert.Equal([(10.0, 30)], Cuts(laser));
    }

    [Fact]
    public void Pause_holds_the_job_and_start_stop_is_one_key()
    {
        VirtualLaser laser = new();
        laser.Receive(Square("Held", new PenSetting(500, 50)));
        laser.PressStartStop();
        laser.Advance(1);
        laser.PressPause();
        laser.Advance(1000);
        Assert.Equal(1, laser.Seconds);
        Assert.False(laser.BeamOn);
        laser.PressResume();
        laser.Advance(1);
        Assert.Equal(2, laser.Seconds);
        laser.PressStartStop();
        Assert.Equal(LaserState.Ready, laser.State);
    }
}
