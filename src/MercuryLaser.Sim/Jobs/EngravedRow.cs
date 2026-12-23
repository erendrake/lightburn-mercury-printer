namespace MercuryLaser.Sim.Jobs;

/// <summary>What one sweep of the head burns.</summary>
/// <param name="Pixels">Left to right whichever way it is swept: 8 pixels to a byte, or one level per pixel when <paramref name="Gray"/>.</param>
/// <param name="Gray">True for 3D mode: a level from 0 (no burn) to 199.</param>
/// <param name="PitchMm">The size of one pixel.</param>
public sealed record EngravedRow(byte[] Pixels, bool Gray, double PitchMm)
{
    public int PixelCount => Pixels.Length * (Gray ? 1 : 8);

    /// <summary>How hard a pixel burns: 0 to 1 of the pen's power for a plain row (0 or 1), or of full power for a gray one.</summary>
    public double Level(int pixel) => Gray
        ? Pixels[pixel] / 199.0
        : (Pixels[pixel / 8] >> (7 - pixel % 8)) & 1;

    /// <summary>The first and last pixel that burn, or null when none do.</summary>
    public (int First, int Last)? Burning()
    {
        int first = 0, last = PixelCount - 1;
        while (first <= last && Level(first) == 0) first++;
        while (last > first && Level(last) == 0) last--;
        return first > last ? null : (first, last);
    }
}
