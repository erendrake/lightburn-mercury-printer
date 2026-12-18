using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>Experiment 25, the stamp test, and the pieces it is made of. Step 2's gray form is a guess; none of it has run.</summary>
public class StampTests
{
    private const int Dpi = 500;

    private static LaserJob BuildStep(int step, StampInput? stamp = null, Dictionary<string, IReadOnlyList<double>>? overrides = null)
    {
        Experiment experiment = StampExperiment.Create();
        ExperimentValues values = new(experiment, overrides ?? new Dictionary<string, IReadOnlyList<double>>());
        return experiment.Steps[step].BuildJob(new ExperimentContext(new LaserSettings(), values, stamp));
    }

    private static double Mm(int pixels) => pixels * 25.4 / Dpi;

    /// <summary>A bitmap with the given rectangles standing (inclusive pixel ranges).</summary>
    private static MonoBitmap Standing(int width, int height, params (int X0, int Y0, int X1, int Y1)[] blocks)
    {
        MonoBitmap bitmap = new(width, height);
        foreach ((int x0, int y0, int x1, int y1) in blocks)
        {
            for (int y = y0; y <= y1; y++) bitmap.SetRun(y, x0, x1);
        }
        return bitmap;
    }

    [Fact]
    public void Shoulder_width_at_45_degrees_and_1_mm_is_1_mm_of_pixels()
    {
        Assert.Equal(20, StampShoulder.WidthPx(45, 1, 500));            // 19.69 px rounds to 20
        Assert.Equal(1, StampShoulder.WidthPx(89.9, 0.01, 250));         // never below 1
        Assert.True(StampShoulder.WidthPx(30, 1, 500) > StampShoulder.WidthPx(60, 1, 500));
        Assert.Equal(39, StampShoulder.WidthPx(45, 2, 500));             // 39.37 px: rounded once, from the mm
    }

    [Fact]
    public void Standing_pixels_are_not_burned()
    {
        // A wide shoulder (30 degrees, 2 mm: 68 px), so the pixels right next to the block stay
        // at step 0 too: only the block and the far background are asserted.
        MonoBitmap standing = Standing(300, 260, (120, 100, 179, 159));
        GrayBitmap burn = StampShoulder.Burn(standing, 30, 2, Dpi, 50);
        int width = StampShoulder.WidthPx(30, 2, Dpi);
        Assert.Equal(68, width);
        byte full = MercuryMachine.GrayLevel(15, 50);

        Assert.Equal(standing.Width, burn.Width);
        Assert.Equal(standing.Height, burn.Height);
        int checkedFull = 0;
        for (int y = 0; y < standing.Height; y++)
        {
            for (int x = 0; x < standing.Width; x++)
            {
                if (standing[x, y])
                {
                    Assert.Equal(0, burn[x, y]);
                    continue;
                }

                // The true distance to the block. The chamfer distance is within about 6 percent of it,
                // so a pixel at least 7 percent past the shoulder must be full.
                double dx = Math.Max(0, Math.Max(120 - x, x - 179)), dy = Math.Max(0, Math.Max(100 - y, y - 159));
                double distance = Math.Sqrt(dx * dx + dy * dy);
                bool straightOut = dx == 0 || dy == 0;
                if (straightOut ? distance >= width : distance >= width * 1.07)
                {
                    Assert.True(burn[x, y] == full, $"Background pixel ({x}, {y}), {distance:0.#} px out, is {burn[x, y]}, not full.");
                    checkedFull++;
                }
            }
        }

        Assert.True(checkedFull > 10000);
    }

    [Fact]
    public void Burn_rises_across_the_shoulder_and_is_full_beyond_it()
    {
        // A standing bar along the left edge, 10 px wide: pixel x is x - 9 px from it.
        MonoBitmap standing = Standing(100, 5, (0, 0, 9, 4));
        GrayBitmap burn = StampShoulder.Burn(standing, 45, 1, Dpi, 50);
        int width = StampShoulder.WidthPx(45, 1, Dpi);
        byte full = MercuryMachine.GrayLevel(15, 50);
        Assert.Equal(100, full);

        int y = 2;
        byte previous = 0;
        for (int x = 10; x < 100; x++)
        {
            int distance = x - 9;
            byte expected = distance >= width
                ? full
                : MercuryMachine.GrayLevel((int)Math.Round(15.0 * distance / width, MidpointRounding.AwayFromZero), 50);
            Assert.Equal(expected, burn[x, y]);
            Assert.True(burn[x, y] >= previous, $"The burn drops at x = {x}.");
            previous = burn[x, y];
        }

        // Partway up the slope the level is in between.
        Assert.InRange(burn[9 + width / 2, y], 40, 60);
        Assert.Equal(full, burn[9 + width, y]);

        // The levels follow the power the way the driver scales it, lowest and highest power too.
        foreach (int power in new[] { 5, 100 })
        {
            GrayBitmap scaled = StampShoulder.Burn(standing, 45, 1, Dpi, power);
            for (int x = 10; x < 100; x++)
            {
                int distance = x - 9;
                int step = distance >= width ? 15 : (int)Math.Round(15.0 * distance / width, MidpointRounding.AwayFromZero);
                Assert.Equal(MercuryMachine.GrayLevel(step, power), scaled[x, y]);
            }

            Assert.Equal(MercuryMachine.GrayTop(power), scaled[99, y]);
        }

        Assert.Equal(10, MercuryMachine.GrayTop(5));
        Assert.Equal(199, MercuryMachine.GrayTop(100));
    }

    [Fact]
    public void Mirror_flips_left_to_right()
    {
        // An L: a tall bar on the left and a foot to the right. Mirrored, the foot points left.
        MonoBitmap standing = Standing(400, 300, (100, 50, 140, 250), (100, 210, 300, 250));
        HashSet<PixelPoint> plain = JobDecoder.Decode(BuildStep(0, new StampInput(standing, 45, 1, Mirror: false)).Bytes).BurnedPixels(1);
        HashSet<PixelPoint> mirrored = JobDecoder.Decode(BuildStep(0, new StampInput(standing, 45, 1, Mirror: true)).Bytes).BurnedPixels(1);

        Assert.NotEqual(plain, mirrored);
        int sum = plain.Min(p => p.X) + plain.Max(p => p.X);
        Assert.Equal(sum, mirrored.Min(p => p.X) + mirrored.Max(p => p.X));
        HashSet<PixelPoint> flippedBack = mirrored.Select(p => new PixelPoint(sum - p.X, p.Y)).ToHashSet();
        Assert.Equal(plain, flippedBack);

        // The gray step is flipped too.
        DecodedJob grayPlain = JobDecoder.Decode(BuildStep(1, new StampInput(standing, 45, 1, Mirror: false)).Bytes);
        DecodedJob grayMirrored = JobDecoder.Decode(BuildStep(1, new StampInput(standing, 45, 1, Mirror: true)).Bytes);
        Assert.Equal(grayPlain.BurnedPixels(1), grayMirrored.BurnedPixels(1).Select(p => new PixelPoint(sum - p.X, p.Y)).ToHashSet());
    }

    [Fact]
    public void Step_1_fills_the_background_in_black_and_white()
    {
        LaserJob job = BuildStep(0);
        DecodedJob decoded = JobDecoder.Decode(job.Bytes);
        MonoBitmap artwork = StampArtwork.Default(Dpi);

        Assert.Equal("E25S1Plain", decoded.Name);
        Assert.Contains("ESC%A", decoded.Commands);
        Assert.DoesNotContain("ESC%D", decoded.Commands);
        Assert.NotEmpty(decoded.Rows);
        Assert.All(decoded.Rows, row => Assert.False(row.Gray));
        Assert.All(decoded.Rows, row => Assert.Equal(1, row.Pen));
        Assert.Equal(new PenSetting(200, 50), decoded.Pens[0]);
        Assert.Empty(decoded.Cuts);

        // Exactly the pixels that do not stand are burned, over the picture's whole extent, front left.
        HashSet<PixelPoint> burned = decoded.BurnedPixels(1);
        (int left, int top, int right, int bottom) = decoded.EngravedBounds(1);
        Assert.Equal(artwork.Width, right - left + 1);
        Assert.Equal(artwork.Height, bottom - top + 1);
        Assert.InRange(Mm(left - MercuryMachine.XOffset(Dpi)), 29.9, 30.1);
        Assert.InRange(Mm(bottom + 1), 389.9, 390.1);
        int expected = 0;
        for (int y = 0; y < artwork.Height; y++)
        {
            for (int x = 0; x < artwork.Width; x++)
            {
                if (artwork[x, y]) Assert.DoesNotContain(new PixelPoint(left + x, top + y), burned);
                else expected++;
            }
        }
        Assert.Equal(expected, burned.Count);
    }

    [Fact]
    public void Step_2_is_gray_rows()
    {
        LaserJob job = BuildStep(1);
        DecodedJob decoded = JobDecoder.Decode(job.Bytes);
        MonoBitmap artwork = StampArtwork.Default(Dpi);

        Assert.Equal("E25S2Slope", decoded.Name);
        Assert.Contains("ESC%D", decoded.Commands);
        Assert.DoesNotContain("ESC%A", decoded.Commands);
        Assert.All(decoded.Rows, row => Assert.True(row.Gray));

        // The levels are the driver's shoulder steps, from the first up to full.
        HashSet<byte> levels = decoded.Rows.SelectMany(r => r.Pixels).Where(b => b != 0).ToHashSet();
        HashSet<byte> shoulder = Enumerable.Range(1, 15).Select(s => MercuryMachine.GrayLevel(s, 50)).ToHashSet();
        Assert.Subset(shoulder, levels);
        Assert.Contains(MercuryMachine.GrayLevel(15, 50), levels);
        Assert.True(levels.Count >= 10, $"Only {levels.Count} levels in the shoulder.");

        // The same placement as step 1, and nothing standing burns.
        (int left, int top, int right, int bottom) = decoded.EngravedBounds(1);
        Assert.Equal(JobDecoder.Decode(BuildStep(0).Bytes).EngravedBounds(1), (left, top, right, bottom));
        HashSet<PixelPoint> burned = decoded.BurnedPixels(1);
        for (int y = 0; y < artwork.Height; y++)
        {
            for (int x = 0; x < artwork.Width; x++)
            {
                if (artwork[x, y]) Assert.DoesNotContain(new PixelPoint(left + x, top + y), burned);
            }
        }
    }

    [Fact]
    public void A_stamp_over_200_by_150_mm_is_refused_with_its_size()
    {
        // 210 x 100 mm and 100 x 160 mm at 500 DPI.
        MonoBitmap wide = Standing(4133, 1968, (10, 10, 20, 20));      // 209.96 x 99.97 mm
        MonoBitmap tall = Standing(1968, 3150, (10, 10, 20, 20));
        foreach (int step in new[] { 0, 1 })
        {
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => BuildStep(step, new StampInput(wide, 45, 1, false)));
            Assert.Equal("The stamp would be 210 x 100 mm. Make the text shorter; the stamp may be up to 200 x 150 mm.", error.Message);
            error = Assert.Throws<InvalidOperationException>(() => BuildStep(step, new StampInput(tall, 45, 1, false)));
            // 160.02 mm: sizes are rounded up, so a stamp over the limit never reads as the limit.
            Assert.Equal("The stamp would be 100 x 161 mm. Make the text shorter; the stamp may be up to 200 x 150 mm.", error.Message);
        }

        // The window refuses with the same words before drawing.
        Assert.Equal("The stamp would be 250 x 40 mm. Make the text shorter; the stamp may be up to 200 x 150 mm.",
            Assert.Throws<InvalidOperationException>(() => StampExperiment.CheckSize(250, 40)).Message);
        Assert.Equal("The stamp would be 201 x 40 mm. Make the text shorter; the stamp may be up to 200 x 150 mm.",
            Assert.Throws<InvalidOperationException>(() => StampExperiment.CheckSize(200.01, 40)).Message);
        StampExperiment.CheckSize(200, 150);
        StampExperiment.CheckSize(2000 * 25.4 / 254, 150.0000000001);       // a rounding hair over is not over

        // Just inside the limit builds.
        MonoBitmap largest = Standing(3937, 2952, (10, 10, 20, 20));
        Assert.NotEmpty(BuildStep(0, new StampInput(largest, 45, 1, false)).Bytes);
    }

    [Fact]
    public void The_default_artwork_is_a_T_in_an_oval_about_60_by_47_mm()
    {
        MonoBitmap artwork = StampArtwork.Default(Dpi);
        Assert.InRange(Mm(artwork.Width), 55, 65);
        Assert.InRange(Mm(artwork.Height), 40, 50);

        // The middle of the T's bar stands; just under the bar, beside the stem, does not.
        int cx = artwork.Width / 2, cy = artwork.Height / 2;
        int capPx = (int)Math.Round(15 * Dpi / 25.4);
        Assert.True(artwork[cx, cy - capPx / 2 + 2]);
        Assert.True(artwork[cx, cy]);
        Assert.False(artwork[cx - (int)Math.Round(6 * Dpi / 25.4), cy]);

        // The corners and the edges' middles are border, outside the ring.
        Assert.False(artwork[0, 0]);
        Assert.False(artwork[cx, 0]);
        Assert.False(artwork[0, cy]);
        // The ring crosses the middle row on both sides: 5 mm of border, then 3 mm of ring.
        int margin = (int)Math.Round(5 * Dpi / 25.4), ring = (int)Math.Round(3 * Dpi / 25.4);
        Assert.True(artwork[margin + ring / 2, cy]);
        Assert.True(artwork[artwork.Width - 1 - margin - ring / 2, cy]);
        Assert.False(artwork[margin + ring + 3, cy]);
    }

    [Fact]
    public void The_oval_sits_a_margin_outside_the_text()
    {
        // A 100 x 40 px block of "text" at 254 DPI (10 px per mm), margin 5 mm, ring 3 mm.
        MonoBitmap text = Standing(300, 200, (50, 80, 149, 119));
        MonoBitmap framed = StampArtwork.Frame(text, 254, 5, 3);

        // Semi-axes inside the ring: half the text times the square root of 2, plus the margin.
        double aInner = 50 * Math.Sqrt(2) + 50, bInner = 20 * Math.Sqrt(2) + 50;
        double aOuter = aInner + 30, bOuter = bInner + 30;
        Assert.Equal((int)Math.Ceiling(2 * (aOuter + 50)), framed.Width);
        Assert.Equal((int)Math.Ceiling(2 * (bOuter + 50)), framed.Height);

        // The window uses the same sum to refuse long text before drawing it.
        Assert.Equal((int)Math.Ceiling(StampArtwork.FramedLength(100, 50, 30)), framed.Width);
        Assert.Equal((int)Math.Ceiling(StampArtwork.FramedLength(40, 50, 30)), framed.Height);

        int cx = framed.Width / 2, cy = framed.Height / 2;
        Assert.True(framed[cx, cy]);                                    // the text, centred
        Assert.False(framed[cx + 50 + 5, cy]);                          // the gap between text and ring
        Assert.True(framed[cx + (int)aInner + 15, cy]);                 // the ring, right of the text
        Assert.True(framed[cx, cy - (int)bInner - 15]);                 // and above it
        Assert.False(framed[cx + (int)aOuter + 10, cy]);                // the border outside the ring
        Assert.False(framed[2, 2]);
    }

    [Fact]
    public void A_frame_around_nothing_asks_for_text()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => StampArtwork.Frame(new MonoBitmap(20, 20), 500, 5, 3));
        Assert.Equal(StampArtwork.EmptyTextMessage, error.Message);
        Assert.Equal("Type the text for the stamp.", StampArtwork.EmptyTextMessage);
    }

    [Fact]
    public void Step_2_sends_the_shoulder_levels_pixel_for_pixel()
    {
        // A small stamp with a ring-like frame and a block, at 60 degrees and 0.5 mm (6 px).
        MonoBitmap standing = Standing(90, 50, (5, 5, 84, 8), (30, 20, 59, 34));
        GrayBitmap expected = StampShoulder.Burn(standing, 60, 0.5, Dpi, 50);
        DecodedJob job = JobDecoder.Decode(BuildStep(1, new StampInput(standing, 60, 0.5, false)).Bytes);

        // The border burns, so the burned box is the picture's box.
        (int left, int top, int right, int bottom) = job.EngravedBounds(1);
        Assert.Equal((standing.Width, standing.Height), (right - left + 1, bottom - top + 1));
        HashSet<int> rows = [];
        foreach (DecodedRow row in job.Rows)
        {
            Assert.True(row.Gray);
            int y = row.Y - top;
            rows.Add(y);
            for (int i = 0; i < row.Pixels.Length; i++)
            {
                int x = row.Left + i - left;
                byte want = x >= 0 && x < standing.Width ? expected[x, y] : (byte)0;     // outside: run-up, blank
                Assert.True(want == row.Pixels[i], $"Pixel ({x}, {y}) is {row.Pixels[i]}, not {want}.");
            }
        }

        Assert.Equal(standing.Height, rows.Count);                  // every row sent once
    }

    [Fact]
    public void Inverting_leaves_the_bits_past_the_right_edge_clear()
    {
        // 13 px wide: the last byte of a row has 3 bits that are not pixels.
        MonoBitmap inverted = StampArtwork.Inverted(new MonoBitmap(13, 2));
        Assert.Equal(new byte[] { 0xFF, 0xF8 }, inverted.Row(0).ToArray());
        Assert.Equal(new byte[] { 0xFF, 0xF8 }, StampArtwork.Mirrored(inverted).Row(1).ToArray());
    }

    [Fact]
    public void The_margin_and_ring_settings_shape_the_default_artwork()
    {
        Dictionary<string, IReadOnlyList<double>> wider = new() { ["marginMm"] = [8], ["ringMm"] = [5] };
        (int l1, _, int r1, _) = JobDecoder.Decode(BuildStep(0).Bytes).EngravedBounds(1);
        (int l2, _, int r2, _) = JobDecoder.Decode(BuildStep(0, overrides: wider).Bytes).EngravedBounds(1);
        Assert.True(r2 - l2 > r1 - l1);
        Assert.Equal(StampArtwork.Default(Dpi, 8, 5).Width, r2 - l2 + 1);
    }

    [Fact]
    public void Both_steps_have_a_picture_of_the_burned_area_on_the_table()
    {
        foreach (int step in new[] { 0, 1 })
        {
            LaserJob job = BuildStep(step);
            PictureShape shape = Assert.Single(job.Picture!.Shapes);
            Assert.True(shape.Filled);
            Assert.Equal(597, job.Picture.TableWidthMm, 3);

            // The picture spans the same box as the burned pixels.
            (int left, int top, int right, int bottom) = JobDecoder.Decode(job.Bytes).EngravedBounds(1);
            int xOffset = MercuryMachine.XOffset(Dpi);
            IEnumerable<Point2> points = shape.Outlines.SelectMany(o => o);
            Assert.Equal(Mm(left - xOffset), points.Min(p => p.X), 6);
            Assert.Equal(Mm(right + 1 - xOffset), points.Max(p => p.X), 6);
            Assert.Equal(Mm(top), points.Min(p => p.Y), 6);
            Assert.Equal(Mm(bottom + 1), points.Max(p => p.Y), 6);

            // Its area is the burned area.
            double area = shape.Outlines.Sum(o => (o.Max(p => p.X) - o.Min(p => p.X)) * (o.Max(p => p.Y) - o.Min(p => p.Y)));
            double burnedArea = JobDecoder.Decode(job.Bytes).BurnedPixels(1).Count * Mm(1) * Mm(1);
            Assert.Equal(burnedArea, area, 3);
        }
    }

    [Fact]
    public void Step_2_waits_for_the_same_go_ahead_as_experiment_23()
    {
        Experiment e = ExperimentCatalog.Get(25);
        Assert.Equal(ExperimentGroup.Stamps, e.Group);
        Assert.Equal(2, e.Steps.Count);
        Assert.Equal(GrayRampExperiment.WaitForCapture, e.Steps[1].SetUp[0]);
        Assert.Equal(GrayRampExperiment.WaitForCapture, ExperimentCatalog.Get(23).Steps[0].SetUp[0]);
        Assert.DoesNotContain(GrayRampExperiment.WaitForCapture, e.Steps[0].SetUp);
        Assert.Empty(DadText.Problems(e));
        Assert.Empty(JobLimitCheck.Warnings(BuildStep(0), new ExperimentLimits()));
        Assert.Empty(JobLimitCheck.Warnings(BuildStep(1), new ExperimentLimits()));
        Assert.Equal(["power", "speed", "marginMm", "ringMm"], e.Parameters.Select(p => p.Name));
        Assert.Equal([50.0], e.Parameters[0].Default);
        Assert.Equal([20.0], e.Parameters[1].Default);
        Assert.Equal([5.0], e.Parameters[2].Default);
        Assert.Equal([3.0], e.Parameters[3].Default);
    }
}
