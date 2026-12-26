using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Machine;
using MercuryLaser.MaterialTests;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.MaterialTests;

/// <summary>The Material test window's jobs, read back with JobDecoder.</summary>
public class MaterialTestBuilderTests
{
    private static MaterialTestSpec Quick => MaterialTestPreset.BuiltIn[0].Spec;

    private static MaterialTest Build(MaterialTestSpec spec, DisplayUnits? units = null) => MaterialTestBuilder.Build(new LaserSettings(), spec, units);

    private static List<DecodedJob> Decode(MaterialTest test) => test.Parts.Select(part => JobDecoder.Decode(part.Bytes)).ToList();

    public static TheoryData<int> Presets => [.. Enumerable.Range(0, MaterialTestPreset.BuiltIn.Count)];

    [Theory]
    [MemberData(nameof(Presets))]
    public void Every_preset_makes_jobs_the_send_checks_accept(int preset)
    {
        MaterialTest test = Build(MaterialTestPreset.BuiltIn[preset].Spec);
        Assert.All(test.Notes, note => Assert.Contains("3D mode", note));
        foreach (LaserJob part in test.Parts)
        {
            Assert.Null(SettingsBlockCheck.Problem(part.Bytes));
            Assert.Null(ZeroPowerCheck.Problem(part.Bytes));
            DecodedJob job = JobDecoder.Decode(part.Bytes);
            Assert.Equal(16, job.Pens.Count);
            Assert.Empty(job.Redefinitions);
        }
    }

    [Fact]
    public void The_quick_test_is_one_job()
    {
        Assert.Single(Build(Quick).Parts);
        Assert.Single(Build(MaterialTestPreset.BuiltIn[1].Spec).Parts);
    }

    [Fact]
    public void LightBurns_100_squares_each_get_their_own_speed_and_power_once_over_seven_parts()
    {
        List<DecodedJob> jobs = Decode(Build(new MaterialTestSpec()));
        Assert.Equal(7, jobs.Count);

        List<PenSetting> used = jobs.SelectMany(job => job.PenSelections.Distinct().Select(pen => job.Pens[pen - 1])).ToList();
        Assert.Equal(101, used.Count);
        List<PenSetting> expected = [];
        for (int speed = 50; speed >= 5; speed -= 5)                    // the gentlest row first
        {
            for (int power = 10; power <= 100; power += 10) expected.Add(new PenSetting((int)Math.Round(speed / 1067.0 * 1000), power));
        }

        Assert.Equal(expected, used.Take(100));
        Assert.Equal(new PenSetting((int)Math.Round(60 / 1067.0 * 1000), 25), used[^1]);        // the text, last
    }

    [Fact]
    public void The_gentlest_row_is_at_the_front_and_power_rises_to_the_right()
    {
        DecodedJob job = Decode(Build(Quick)).Single();
        double Front(int pen) => job.CutPoints(pen).Max(p => p.Y);
        double Left(int pen) => job.CutPoints(pen).Min(p => p.X);
        Assert.True(job.Pens[0].SpeedTenths > job.Pens[14].SpeedTenths);
        Assert.True(Front(1) > Front(6) && Front(6) > Front(11));
        Assert.True(Left(1) < Left(2) && Left(4) < Left(5));
        Assert.True(job.Pens[0].PowerPercent < job.Pens[4].PowerPercent);
    }

    [Fact]
    public void With_power_in_the_rows_the_weakest_is_at_the_front()
    {
        MaterialTestSpec spec = Quick with { Rows = Quick.Columns, Columns = Quick.Rows };
        DecodedJob job = Decode(Build(spec)).Single();
        Assert.Equal(20, job.Pens[0].PowerPercent);
        Assert.Equal(100, job.Pens[14].PowerPercent);
        Assert.True(job.CutPoints(1).Max(p => p.Y) > job.CutPoints(15).Max(p => p.Y));
    }

    [Fact]
    public void Squares_are_the_size_asked_for_and_the_test_is_centered()
    {
        MaterialTest test = Build(Quick with { CenterXmm = 200, CenterYmm = 100 });
        DecodedJob job = Decode(test).Single();
        List<MercuryLaser.Geometry.PixelPoint> square = job.CutPoints(1);
        Assert.Equal(197, square.Max(p => p.X) - square.Min(p => p.X));                         // 10 mm at 500 DPI
        Assert.Equal(200, test.LeftMm + test.WidthMm / 2, 6);
        Assert.Equal(410 - 100, test.TopMm + test.DepthMm / 2, 6);
        double left = job.Cuts.Min(c => Math.Min(c.From.X, c.To.X)) - JobDecoder.XOffsetAt500Dpi;
        Assert.InRange(left / 500 * 25.4, test.LeftMm - 0.1, test.LeftMm + 0.1);
    }

    [Fact]
    public void Filled_squares_are_engraved_at_the_chosen_interval_and_the_text_is_still_lines()
    {
        MaterialTestSpec spec = MaterialTestPreset.BuiltIn[1].Spec;
        DecodedJob job = Decode(Build(spec)).Single();
        Assert.Equal(15, job.Rows.Select(row => row.Pen).Distinct().Count());
        Assert.Contains("ESC*t250R", job.CommandText.Replace(";", ""));
        Assert.All(job.Rows, row => Assert.False(row.Gray));
        Assert.All(job.Cuts, cut => Assert.Equal(16, cut.Pen));
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);
        Assert.InRange(right - left + 1, 97, 100);                                              // 10 mm at 250 DPI
        Assert.InRange(bottom - top + 1, 97, 100);
    }

    [Fact]
    public void The_border_comes_after_the_text_and_goes_around_everything()
    {
        MaterialTestSpec spec = Quick with { Border = new MaterialTestLayer(true, 10, 80) };
        List<DecodedJob> jobs = Decode(Build(spec));
        Assert.Equal(2, jobs.Count);
        List<CutSegment> border = jobs[1].Cuts;
        Assert.Equal(4, border.Count);
        IEnumerable<CutSegment> rest = jobs[0].Cuts;
        Assert.True(rest.Min(c => c.To.X) > border.Min(c => c.To.X) && rest.Max(c => c.To.X) < border.Max(c => c.To.X));
        Assert.True(rest.Min(c => c.To.Y) > border.Min(c => c.To.Y) && rest.Max(c => c.To.Y) < border.Max(c => c.To.Y));
    }

    [Fact]
    public void Passes_go_over_the_same_square_again()
    {
        MaterialTestSpec spec = Quick with
        {
            Rows = new(3, MaterialTestParam.Passes, 1, 3, 10),
            Columns = new(2, MaterialTestParam.Power, 50, 100, 10),
            SpeedMmPerSecond = 20,
            Text = Quick.Text with { Enabled = false },
        };
        DecodedJob job = Decode(Build(spec)).Single();
        Assert.Equal([4, 4, 8, 8, 12, 12], Enumerable.Range(1, 6).Select(pen => job.CutsFor(pen).Count()));
    }

    [Fact]
    public void Squares_the_laser_cannot_tell_apart_share_a_setting_and_a_note_says_so()
    {
        MaterialTestSpec spec = Quick with { Rows = new(5, MaterialTestParam.Speed, 5, 7, 10) };
        MaterialTest test = Build(spec);
        Assert.Contains("Some rows will come out the same", Assert.Single(test.Notes));
        List<DecodedJob> jobs = Decode(test);
        Assert.Equal(5 * 5, jobs.Sum(job => job.Cuts.Count(c => c.Pen <= 16 && Math.Abs(c.To.X - c.From.X) == 197)) / 2);
        List<PenSetting> squares = jobs.SelectMany(job => job.PenSelections.Distinct().Select(pen => job.Pens[pen - 1])).SkipLast(1).ToList();
        Assert.Equal(squares.Count, squares.Distinct().Count());
        Assert.True(squares.Count < 25);
    }

    [Fact]
    public void Fills_slower_than_the_laser_can_engrave_get_a_note_and_lines_do_not()
    {
        Assert.Empty(Build(Quick).Notes);
        Assert.Contains("cannot fill slower than 32 mm/s", Assert.Single(Build(Quick with { Mode = MaterialTestMode.Fill }).Notes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_hundred_filled_squares_are_one_3D_job_with_each_power_as_a_level(bool powerInRows)
    {
        MaterialTestAxis speed = new(10, MaterialTestParam.Speed, 100, 900, 5), power = new(10, MaterialTestParam.Power, 10, 100, 5);
        MaterialTestSpec spec = new()
        {
            Rows = powerInRows ? power : speed, Columns = powerInRows ? speed : power,
            Mode = MaterialTestMode.Fill, FillDpi = 500, Border = new MaterialTestLayer(true, 60, 25),
        };
        DecodedJob job = Decode(Build(spec)).Single();
        Assert.All(job.Rows, row => Assert.True(row.Gray));
        Assert.Equal(12, job.PenSelections.Distinct().Count());                 // ten speeds, the text and the border
        Assert.All(job.Pens.Take(10), pen => Assert.Equal(100, pen.PowerPercent));

        // Every speed has every power, over the same area.
        for (int pen = 1; pen <= 10; pen++)
        {
            Dictionary<byte, int> area = job.RowsFor(pen).SelectMany(row => row.Pixels).Where(level => level > 0).CountBy(level => level).ToDictionary();
            Assert.Equal(Enumerable.Range(1, 10).Select(p => (byte)MercuryMachine.GrayTop(p * 10)), area.Keys.Order());
            Assert.All(area.Values, pixels => Assert.Equal(98 * 98, pixels));   // 5 mm at 500 DPI
        }

        // The front row burns first, and it is the gentle one.
        Assert.True(job.Rows[0].Y > job.Rows[^1].Y);
        if (powerInRows) Assert.Equal((byte)MercuryMachine.GrayTop(10), job.Rows[0].Pixels.Max());
        else Assert.True(job.Pens[0].SpeedTenths > job.Pens[9].SpeedTenths);
        Assert.All(job.Cuts, cut => Assert.True(cut.Pen > 10));
    }

    [Fact]
    public void Three_D_mode_is_only_for_fills_that_need_it_and_can_be_switched_off()
    {
        Assert.All(Decode(Build(MaterialTestPreset.BuiltIn[1].Spec)).Single().Rows, row => Assert.False(row.Gray));
        MaterialTestSpec big = MaterialTestPreset.BuiltIn[3].Spec;
        Assert.Single(Build(big).Parts);
        List<DecodedJob> ordinary = Decode(Build(big with { Use3D = false }));
        Assert.Equal(6, ordinary.Count);
        Assert.All(ordinary.SelectMany(job => job.Rows), row => Assert.False(row.Gray));
    }

    [Fact]
    public void Passes_repeat_a_square_in_3D_mode_too()
    {
        MaterialTestSpec spec = new()
        {
            Rows = new(3, MaterialTestParam.Passes, 1, 3, 5), Columns = new(10, MaterialTestParam.Power, 10, 100, 5),
            Mode = MaterialTestMode.Fill, FillDpi = 500, SpeedMmPerSecond = 500,
        };
        DecodedJob job = Decode(Build(spec)).Single();
        Assert.Equal([98, 196, 294], Enumerable.Range(1, 3).Select(pen => job.RowsFor(pen).Count()));
    }

    [Fact]
    public void The_speed_used_is_the_one_written_in_LightBurns_units()
    {
        IReadOnlyList<double> values = MaterialTestBuilder.Values(new(4, MaterialTestParam.Speed, 5, 50, 5), SpeedUnit.InchesPerSecond);
        Assert.Equal([0.2, 0.79, 1.38, 1.97], values.Select(v => Math.Round(v / 25.4, 6)));
        Assert.Equal(1067, MaterialTestBuilder.Values(new(1, MaterialTestParam.Speed, 1067, 1067, 5), SpeedUnit.InchesPerSecond).Single());
    }

    [Fact]
    public void Small_squares_with_every_kind_of_unit_and_a_title_still_fit_together()
    {
        foreach (SpeedUnit unit in SpeedUnit.All)
        {
            MaterialTestSpec spec = new() { Title = "3 mm birch, 12/23", GapMm = 0.5, Rows = new(10, MaterialTestParam.Speed, 5, 50, 2), Columns = new(10, MaterialTestParam.Power, 10, 100, 2) };
            MaterialTest test = Build(spec, new DisplayUnits(unit, DistanceUnit.Inches));
            Assert.All(Decode(test), job => Assert.NotEmpty(job.Cuts));
        }
    }

    [Fact]
    public void The_pictures_show_the_whole_test_with_this_part_on_top()
    {
        MaterialTest test = Build(new MaterialTestSpec());
        int all = test.Parts.Sum(part => part.Picture!.Shapes.Count);
        JobPicture closeUp = test.CloseUp(2);
        Assert.Equal(all, closeUp.Shapes.Count);
        Assert.All(closeUp.Shapes.SelectMany(s => s.Outlines).SelectMany(o => o), p =>
        {
            Assert.InRange(p.X, 0, closeUp.TableWidthMm);
            Assert.InRange(p.Y, 0, closeUp.TableHeightMm);
        });
        Assert.Equal(test.Parts[2].Picture!.Shapes.Count, closeUp.Shapes.Count(s => s.Color!.Value.R == 0));
    }

    [Theory]
    [InlineData(-1000, -1000)]
    [InlineData(1000, 1000)]
    [InlineData(12.3, -45.6)]
    public void Dragged_anywhere_it_stops_at_the_edge_and_can_still_be_built(double x, double y)
    {
        MaterialTest test = Build(Quick);
        MercuryLaser.Geometry.Point2 by = test.Box.KeptOnTable(new(x, y), test.Parts[0].Picture!.TableWidthMm, test.Parts[0].Picture!.TableHeightMm);
        if (Math.Abs(x) < 100) Assert.Equal(new MercuryLaser.Geometry.Point2(x, y), by);

        MaterialTest moved = Build(Quick with { CenterXmm = Math.Round(299 + by.X, 2), CenterYmm = Math.Round(205 - by.Y, 2) });
        Assert.InRange(moved.LeftMm, test.LeftMm + by.X - 0.01, test.LeftMm + by.X + 0.01);
        Assert.InRange(moved.TopMm, test.TopMm + by.Y - 0.01, test.TopMm + by.Y + 0.01);
    }

    public static TheoryData<string, MaterialTestSpec> Refused => new()
    {
        { "both change the speed", Quick with { Columns = Quick.Rows } },
        { "Min is larger than Max", Quick with { Rows = Quick.Rows with { Min = 30 } } },
        { "still burns at 0", Quick with { Columns = Quick.Columns with { Min = 0 } } },
        { "hang over the edge", Quick with { CenterXmm = 5 } },
        { "bigger than the", new MaterialTestSpec { Rows = new(20, MaterialTestParam.Speed, 5, 50, 30) } },
        { "The title cannot have", Quick with { Title = "birch?" } },
        { "Count must be", Quick with { Rows = Quick.Rows with { Count = 0 } } },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void What_cannot_work_is_refused_in_plain_words(string says, MaterialTestSpec spec)
    {
        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => Build(spec));
        Assert.Contains(says, refusal.Message);
    }
}
