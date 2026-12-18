namespace MercuryLaser.Tests.Support;

/// <summary>One engraved row, as the laser would see it.</summary>
/// <param name="Left">Machine X of the row's leftmost pixel.</param>
/// <param name="Y">The row's Y.</param>
/// <param name="Pixels">The row's bytes in left-to-right order, whichever way it was sent.</param>
/// <param name="Pen">The pen selected when the row was sent.</param>
/// <param name="LeftToRight">The direction the head travels.</param>
/// <param name="Depth">True in 3D mode, where each byte of Pixels is one pixel's burn level.</param>
/// <param name="Sent">The row exactly as it appears in the job, from ESC to the last byte.</param>
internal sealed record DecodedRow(int Left, int Y, byte[] Pixels, int Pen, bool LeftToRight, byte[] Sent, bool Depth = false)
{
    public int Right => Left + (Depth ? Pixels.Length : Pixels.Length * 8);

    /// <summary>Machine X of every burning pixel, left to right.</summary>
    public IEnumerable<int> BurnedXs()
    {
        for (int i = 0; i < Pixels.Length; i++)
        {
            if (Depth)
            {
                if (Pixels[i] != 0) yield return Left + i;
                continue;
            }
            for (int bit = 0; bit < 8; bit++)
            {
                if ((Pixels[i] & (0x80 >> bit)) != 0) yield return Left + i * 8 + bit;
            }
        }
    }
}
