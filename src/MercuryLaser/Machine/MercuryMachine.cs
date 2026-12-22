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

    /// <summary>The speed a pen really gets, once rounded to the 0.1% steps the laser has.</summary>
    public static double SteppedSpeed(double mmPerSecond) =>
        PenSetting.FromPercent(SpeedPercent(mmPerSecond), 0).SpeedTenths * SlowestSpeedMmPerSecond;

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
    public static int RasterPadBytes(int speedTenths, int dpi) => (RasterPadPixels(speedTenths, dpi) + 7) >> 3;

    /// <summary>
    /// The same run-up in pixels, which is what 3D mode uses: 138 at speed 50.0 and 500 DPI
    /// (matches three real captured jobs).
    /// </summary>
    public static int RasterPadPixels(int speedTenths, int dpi)
    {
        int v = SpeedMax * speedTenths / 1000;
        int d = v * v * 10 / (Acc * 19600);
        int mm = Math.Clamp((d + 5) / 10 + 2, LenMin, LenMax);
        return (mm * dpi * 1000 / 2540 + 5) / 10;
    }

    /// <summary>
    /// <see cref="RasterPadBytes(int, int)"/> multiplied by <paramref name="scale"/>, rounded
    /// (halves to even, as <see cref="Math.Round(double)"/> does), and never below one byte.
    /// A scale of 1.0 gives the driver's padding exactly. For the shorter run-up experiment.
    /// </summary>
    public static int RasterPadBytes(int speedTenths, int dpi, double scale) =>
        Math.Max(1, (int)Math.Round(RasterPadBytes(speedTenths, dpi) * scale));

    /// <summary>
    /// <see cref="RasterPadPixels(int, int)"/> multiplied by <paramref name="scale"/>, rounded,
    /// and never below 8 pixels. For the shorter run-up experiment.
    /// </summary>
    public static int RasterPadPixels(int speedTenths, int dpi, double scale) =>
        Math.Max(8, (int)Math.Round(RasterPadPixels(speedTenths, dpi) * scale));

    /// <summary>The deepest 3D mode level: the driver counts 200, from 0 (no burn) to 199.</summary>
    public const byte DeepestLevel = 199;

    /// <summary>
    /// The byte the old driver sends in 3D mode for a level of 0 to <see cref="DeepestLevel"/>:
    /// the level scaled by the pen's power, rounded down. Matches every pixel of two captured jobs.
    /// </summary>
    public static byte DepthByte(int level, int penPower) => (byte)(level * penPower / 100);

    /// <summary>
    /// A 16-step shoulder, in percent of the darkest level, for the stamp experiment. Probably
    /// the INI's [SHOULDER] list; the driver's code indexes a table like it (0x40b263). Captured
    /// jobs show that 3D mode uses all 200 levels and that stamp mode has a steeper edge of its own.
    /// </summary>
    public static IReadOnlyList<int> ShoulderTable { get; } = [0, 6, 13, 19, 26, 33, 39, 46, 53, 59, 66, 73, 79, 86, 93, 100];

    /// <summary>
    /// The level for one of the 16 shoulder steps, with the pen at
    /// <paramref name="penPower"/> percent: <c>ShoulderTable[step] x ((power x 199 + 50) / 100) / 100</c>,
    /// integer arithmetic. Power 50 gives 0 to 100, power 100 gives 0 to 199. From the driver's
    /// code (0x40b263, 0x40f189); never run.
    /// </summary>
    public static byte GrayLevel(int step, int penPower)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(step, ShoulderTable.Count);
        return (byte)(ShoulderTable[step] * GrayTop(penPower) / 100);
    }

    /// <summary>The darkest stamp level for a pen power: <c>(power x 199 + 50) / 100</c>. 100 at power 50, as in the captured stamp job.</summary>
    public static int GrayTop(int penPower)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(penPower);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(penPower, 100);
        return (penPower * 199 + 50) / 100;
    }
}
