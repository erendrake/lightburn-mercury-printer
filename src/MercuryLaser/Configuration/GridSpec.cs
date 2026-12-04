namespace MercuryLaser.Configuration;

/// <summary>One block of the test pattern: three powers across, two speeds down.</summary>
public sealed class GridSpec
{
    public double[] Powers { get; set; } = [];
    public double[] Speeds { get; set; } = [];
}
