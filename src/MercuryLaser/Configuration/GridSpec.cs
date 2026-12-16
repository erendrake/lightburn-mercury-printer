namespace MercuryLaser.Configuration;

/// <summary>
/// One block of the test pattern: the powers go across, the speeds go down, one square for
/// each pair. Both empty leaves the block out.
/// </summary>
public sealed class GridSpec
{
    public double[] Powers { get; set; } = [];
    public double[] Speeds { get; set; } = [];
}
