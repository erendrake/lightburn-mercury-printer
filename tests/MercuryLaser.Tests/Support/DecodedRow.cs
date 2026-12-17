namespace MercuryLaser.Tests.Support;

/// <summary>One engraved row, as the laser would see it.</summary>
/// <param name="Left">Machine X of the row's leftmost pixel.</param>
/// <param name="Y">The row's Y.</param>
/// <param name="Pixels">
/// The row's bytes in left-to-right order, whichever way it was sent: 8 pixels to a byte,
/// or one level per pixel when <paramref name="Gray"/>.
/// </param>
/// <param name="Pen">The pen selected when the row was sent.</param>
/// <param name="LeftToRight">The direction the head travels.</param>
/// <param name="Sent">The row exactly as it appears in the job, from ESC to the last byte.</param>
/// <param name="Gray">True for a 3D mode row (after ESC %D;): one byte per pixel, 0 for no burn.</param>
internal sealed record DecodedRow(int Left, int Y, byte[] Pixels, int Pen, bool LeftToRight, byte[] Sent, bool Gray = false)
{
    public int Right => Left + Pixels.Length * (Gray ? 1 : 8);

    /// <summary>Machine X of every burning pixel, left to right. For a gray row, every pixel above level 0.</summary>
    public IEnumerable<int> BurnedXs()
    {
        if (Gray)
        {
            for (int i = 0; i < Pixels.Length; i++)
            {
                if (Pixels[i] != 0) yield return Left + i;
            }
            yield break;
        }

        for (int i = 0; i < Pixels.Length; i++)
        {
            for (int bit = 0; bit < 8; bit++)
            {
                if ((Pixels[i] & (0x80 >> bit)) != 0) yield return Left + i * 8 + bit;
            }
        }
    }
}
