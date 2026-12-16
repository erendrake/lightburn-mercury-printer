namespace MercuryLaser.Conversion;

/// <summary>
/// What the job will do, laid out on the laser's table, for drawing a picture of it.
/// Everything is in millimetres from the laser's home corner (back left): x to the
/// right, y toward the front. This is made from the same shapes the job itself is made
/// from, after they have been placed, so it shows where the laser will really work.
/// </summary>
/// <param name="TableWidthMm">Width of the bed in use (from the settings), from the home corner.</param>
/// <param name="TableHeightMm">Depth of the bed in use, back to front.</param>
/// <param name="Shapes">Engraved areas first, then cut lines, so the lines are drawn on top.</param>
public sealed record JobPicture(double TableWidthMm, double TableHeightMm, IReadOnlyList<PictureShape> Shapes)
{
    /// <summary>Where the drawing's 0, 0 is on the table. Null when the drawing has no such corner (a printout).</summary>
    public OriginMark? Origin { get; init; }
}
