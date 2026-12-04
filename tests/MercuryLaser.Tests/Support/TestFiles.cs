namespace MercuryLaser.Tests.Support;

/// <summary>Finds the files in the Fixtures folder, which the build copies beside the tests.</summary>
internal static class TestFiles
{
    /// <summary>
    /// The one real job we have: printed to a file from CorelDRAW X8 through the old 32-bit
    /// driver on 2026-12-02. Two hairline squares, a filled square, a filled rectangle, "TEST".
    /// </summary>
    public const string CapturedJob = "captured-job.bin";

    /// <summary>The same drawing, saved from LightBurn 2.2.02.</summary>
    public const string LightBurnProject = "Big_Laser_Test_File.lbrn2";

    public static string PathTo(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public static byte[] Read(string name) => File.ReadAllBytes(PathTo(name));
}
