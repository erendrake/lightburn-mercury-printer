using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>
/// Experiment 24: a job bigger than the laser's memory, at power 0, made of rows that do not
/// compress. The job is only built when its step is shown or sent: at the defaults it is about 20 MB.
/// </summary>
public static class LargeJobExperiment
{
    private const double LeftMm = 30;
    private const double FrontMarginMm = 20;
    private const double BackMarginMm = 5;
    private static readonly PenSetting NoBurn = PenSetting.FromPercent(90, 0);
    private static readonly Lazy<Experiment> Self = new(Create);

    /// <summary>Builds the experiment. Nothing big is made until the step's job is asked for.</summary>
    public static Experiment Create() => new(
        24, ExperimentGroup.OnlyWhenChrisAsks, "Does a very large job run to the end?",
        "A power 0 setting may not turn the laser off: two runs on 2026-12-19 fit the laser keeping the place's last power when it is sent FS0 (docs/testing.md). So run experiment 3 on cardboard before this one, right after a job that burned with its first setting. " +
        "A 1-bit fill at FS0 (no burn), speed 90, pen 1, every row alternating 0xAA / 0x55 bytes so each byte is its own run (2 bytes each in the job). " +
        "At the defaults, 130 x 400 mm at 1000 DPI, the job is about 20.6 MB (19.7 MiB), over the 16 MB of memory the manual gives. " +
        "Does it stream through, or stop? About 15,700 rows of about 170 mm with run-up: roughly an hour if speed 90 is about 960 mm/s (not measured). " +
        "Every connection has a 20-second send timeout, and it covers the whole write of the job, not just a stall: the job must be accepted " +
        "within about 20 s, which needs a link of about 1 MB/s or better for 20 MB. So Not sent on its own does not show that the laser stopped " +
        "taking data; it may only mean the link is slower than that. The bytes and time of an earlier ordinary send in the send log give the real " +
        "rate, so you can tell the two apart. The same limit applies to any job, not just this one: a large photo job would hit it too. " +
        "Dad is told not to send again and to note the panel. " +
        "The send log keeps a copy of the .prn for each send, about 20 MB each. The window builds the job when the step is shown, not when Send is clicked; " +
        "the catalog tests build it 10 mm tall.",
        true,
        [
            new ExperimentParameter("widthMm", "Width of the area", ParameterUnit.Millimetres, [130], 10, 200),
            new ExperimentParameter("heightMm", "Depth of the area, back to front", ParameterUnit.Millimetres, [400], 10, 400),
            new ExperimentParameter("dpi", "Resolution of the rows", ParameterUnit.Dpi, [1000], 200, 1000),
        ],
        [
            new ExperimentStep(
                "A very large job that burns nothing",
                "A piece of cardboard, flat and held down",
                [
                    ChrisAsksText.OnlyWhenAsked,
                    FillSettingsText.UntriedText,
                    "Put the cardboard on the table at the front left, reaching all the way to the back.",
                    "This job is very large, so sending it takes longer than usual: up to about 40 seconds.",
                ],
                [
                    "If the window says Not sent, do not send it again, even if the window says to, and do not delete anything on the laser's panel. Write down what the panel shows, and tell Chris. That is a useful answer too.",
                    "The head sweeps left and right over the cardboard, moving slowly toward you. Nothing should be burned.",
                    "It takes a long time. Tell Chris whether the head got nearly to the front edge of the table, or stopped partway, and write down any message on the panel.",
                ],
                Build,
                [
                    "If the cardboard gets marked or smokes, press Stop on the laser and tell Chris. Nothing should burn in this job.",
                    "If the panel shows an error or the head stops partway, write down the message, switch the laser off and on, then tell Chris.",
                ],
                "Compare where it stops with the job size: the CLI prints the byte count."),
        ]);

    /// <summary>
    /// The job's size in bytes without building it: the rows, which are nearly all of it. A
    /// built job is a few hundred bytes larger (the header and the end).
    /// </summary>
    public static long EstimatedBytes(ExperimentValues values)
    {
        int dpi = (int)values.One("dpi");
        int stride = WidthPx(values.One("widthMm"), dpi) / 8;
        long rows = WriterJob.Px(values.One("heightMm"), dpi);
        int pad = MercuryMachine.RasterPadBytes(NoBurn.SpeedTenths, dpi);
        int length = (pad + stride + pad + 7) / 8 * 8;
        int trailing = length - pad - stride;

        // Zero runs are split at LongestRun; every content byte differs from the next, so each is a run.
        int body = 2 + 2 * Runs(pad) + 2 * stride + 2 * Runs(trailing) + 2;
        long row = $"\x1b*b{body}W".Length + body + $"PR{length * 8},0;".Length;
        long between = "PR0,1;".Length;
        return rows * row + rows / 2 + (rows - 1) * between;            // every second row runs leftward: one more byte for the minus
    }

    private static int Runs(int zeros) => (zeros + RasterRowEncoder.LongestRun - 1) / RasterRowEncoder.LongestRun;

    /// <summary>The width in pixels, whole bytes only, so every byte of a row is pattern.</summary>
    private static int WidthPx(double widthMm, int dpi) => Math.Max(8, WriterJob.Px(widthMm, dpi) / 8 * 8);

    private static LaserJob Build(ExperimentContext context)
    {
        LaserSettings settings = context.Settings;
        int dpi = (int)context.Values.One("dpi");
        double widthMm = context.Values.One("widthMm"), heightMm = context.Values.One("heightMm");
        double bedDepth = JobBuilder.Bed(settings).DepthMm;
        double top = Math.Max(BackMarginMm, bedDepth - FrontMarginMm - heightMm);
        WriterJob.CheckOnBed(settings, LeftMm, top, LeftMm + widthMm, top + heightMm);

        int widthPx = WidthPx(widthMm, dpi), heightPx = WriterJob.Px(heightMm, dpi);
        MonoBitmap bitmap = new(widthPx, heightPx);
        for (int i = 0; i < bitmap.Bits.Length; i++)
        {
            bitmap.Bits[i] = (i % bitmap.Stride) % 2 == 0 ? (byte)0xAA : (byte)0x55;
        }

        JobWriter writer = new(dpi, Self.Value.JobName(1, "Large"), [NoBurn]);
        writer.EngraveBitmap(1, WriterJob.Px(LeftMm, dpi), WriterJob.Px(top, dpi), bitmap);
        byte[] bytes = writer.Finish(WriterJob.ParkX(settings, LeftMm + widthMm, dpi));

        List<Point2> area = WriterJob.Square(LeftMm, top, 1).Select(p => new Point2(
            LeftMm + (p.X - LeftMm) * widthMm, top + (p.Y - top) * heightMm)).ToList();
        return WriterJob.Make(settings, bytes,
            [new PenSummary(1, "No burn", "Fill", 0, 90, 1, $"fill {widthMm:0.#} x {heightMm:0.#} mm at power 0", null)],
            [new PictureShape(1, null, Filled: true, EvenOdd: false, [area])],
            $"A {widthMm:0.#} x {heightMm:0.#} mm area that burns nothing, its top-left corner at {LeftMm:0.#}, {top:0.#} mm from the laser's home corner.",
            [$"The job is {bytes.Length:N0} bytes, on purpose."]);
    }
}
