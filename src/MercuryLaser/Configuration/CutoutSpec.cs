namespace MercuryLaser.Configuration;

/// <summary>The rectangle cut around the whole test pattern, last.</summary>
public sealed class CutoutSpec
{
    public bool Enabled { get; set; } = true;
    public double Power { get; set; } = 100;
    public double Speed { get; set; } = 2.0;
}
