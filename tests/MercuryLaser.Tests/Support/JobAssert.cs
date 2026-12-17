namespace MercuryLaser.Tests.Support;

/// <summary>Checks on a whole decoded job that several test classes share.</summary>
internal static class JobAssert
{
    /// <summary>
    /// The point of engraving front to back: smoke blows toward the back, so nothing may be
    /// burned in front of a row that is already done unless it is off to the side of it.
    /// Rows are compared by the pixels they burn, not by their run-up.
    /// </summary>
    public static void SmokeNeverCrossesFinishedWork(DecodedJob job)
    {
        List<(int Y, int Left, int Right)> done = [];
        foreach (DecodedRow row in job.Rows)
        {
            List<int> burned = [.. row.BurnedXs()];
            if (burned.Count == 0) continue;
            (int y, int left, int right) = (row.Y, burned[0], burned[^1]);
            foreach ((int doneY, int doneLeft, int doneRight) in done)
            {
                bool overlaps = left <= doneRight && doneLeft <= right;
                Assert.False(overlaps && y > doneY,
                    $"Row at y {y} (x {left} to {right}) is in front of finished work at y {doneY} (x {doneLeft} to {doneRight}).");
            }
            done.Add((y, left, right));
        }
    }
}
