namespace MercuryLaser.Machine;

/// <summary>
/// Facts about the GCC LaserPro Mercury. The constants come from the old driver's
/// GL358_MER.ini and the decoded job format. See docs/job-format.md.
/// </summary>
public static class MercuryMachine
{
    /// <summary>Setting slots in a job. Each holds one speed and one power.</summary>
    public const int Pens = 16;

    /// <summary>
    /// The bed on dad's laser, measured on 2026-12-08. The width is by eye with a ruler
    /// (about 23.5 inches). The depth is from two test cuts: a pattern aimed 20 mm from the
    /// front edge landed 24 mm from it both times, so the front edge is 410 mm from the
    /// laser's zero, not the 406 the ruler gave. The old driver's INI says 635 x 458 mm
    /// (25 x 18 inches), which is larger than the bed that is there.
    /// </summary>
    public const double TableXmm = 597.0;
    public const double TableYmm = 410.0;

    /// <summary>The resolutions the old driver offers. Only 500 has been seen in a real job.</summary>
    public static readonly int[] DpiChoices = [1000, 600, 500, 300, 250, 200];

    private const int SpeedMax = 1067;   // [MACHINE] SPEED_MAX, mm per second
    private const int Acc = 3;           // [MACHINE] ACC
    private const int LenMin = 3;        // [MACHINE] LEN_MIN, mm
    private const int LenMax = 24;       // [MACHINE] LEN_MAX, mm
    private const int OffsetUm = 1000;   // [MACHINE] OFFSET, 0.001 mm

    /// <summary>
    /// What speed 100% means, in millimetres per second. The driver's SPEED_MAX, and the
    /// manual's "0.1% to 100% of 42 inch/sec" (42 x 25.4 = 1066.8). Not measured on the laser.
    /// </summary>
    public const double TopSpeedMmPerSecond = SpeedMax;

    /// <summary>The slowest the laser can be told to go: speed 0.1%.</summary>
    public const double SlowestSpeedMmPerSecond = TopSpeedMmPerSecond / 1000;

    /// <summary>A real speed as the percent of top speed that a pen is set to. Not clamped.</summary>
    public static double SpeedPercent(double mmPerSecond) => mmPerSecond / TopSpeedMmPerSecond * 100;

    /// <summary>Machine X = page X + this. 490 at 500 DPI (matches a real captured job).</summary>
    public static int XOffset(int dpi) => LenMax * dpi * 10 / 254 + dpi * OffsetUm / 25400 - 1;

    /// <summary>
    /// Blank run-up bytes the driver puts on each side of an engraved row, so the head
    /// is up to speed before it burns. Depends on the pen's speed.
    /// 18 bytes at speed 50.0 and 500 DPI (matches a real captured job).
    /// </summary>
    /// <param name="speedTenths">Pen speed in 0.1% units, as in the job's VS command.</param>
    public static int RasterPadBytes(int speedTenths, int dpi)
    {
        int v = SpeedMax * speedTenths / 1000;
        int d = v * v * 10 / (Acc * 19600);
        int mm = Math.Clamp((d + 5) / 10 + 2, LenMin, LenMax);
        int px = (mm * dpi * 1000 / 2540 + 5) / 10;
        return (px + 7) >> 3;
    }

    /// <summary>
    /// <see cref="RasterPadBytes(int, int)"/> multiplied by <paramref name="scale"/>, rounded
    /// (halves to even, as <see cref="Math.Round(double)"/> does), and never below one byte.
    /// A scale of 1.0 gives the driver's padding exactly. For the shorter run-up experiment.
    /// </summary>
    public static int RasterPadBytes(int speedTenths, int dpi, double scale) =>
        Math.Max(1, (int)Math.Round(RasterPadBytes(speedTenths, dpi) * scale));
}
