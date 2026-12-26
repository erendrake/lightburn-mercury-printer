using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Golden;

/// <summary>
/// A coarse picture of a decoded job in plain characters, for the golden summaries. It is
/// there so a change to what a drawing turns into shows up in a text diff as a changed
/// shape, not only as changed numbers. '#' is engraved, '*' is a cut, '.' is untouched.
/// Machine coordinates: the top line is the back of the table.
/// </summary>
internal static class TextPicture
{
    private const int MaxColumns = 72;
    private const int MaxLines = 36;

    public static string Draw(DecodedJob job)
    {
        HashSet<PixelPoint> burned = [];
        foreach (DecodedRow row in job.Rows)
        {
            foreach (int x in row.BurnedXs()) burned.Add(new PixelPoint(x, row.Y));
        }
        List<PixelPoint> cutPoints = job.Cuts.SelectMany(c => new[] { c.From, c.To }).ToList();
        List<PixelPoint> all = [.. burned, .. cutPoints];
        if (all.Count == 0) return "(nothing burned or cut)\n";

        int left = all.Min(p => p.X), right = all.Max(p => p.X);
        int top = all.Min(p => p.Y), bottom = all.Max(p => p.Y);
        int spanX = right - left + 1, spanY = bottom - top + 1;

        // A character is about twice as tall as it is wide, so a cell covers twice as many pixels down as across.
        int cellWidth = Math.Max(1, (int)Math.Ceiling(spanX / (double)MaxColumns));
        cellWidth = Math.Max(cellWidth, (int)Math.Ceiling(spanY / (2.0 * MaxLines)));
        int cellHeight = cellWidth * 2;
        int columns = (spanX + cellWidth - 1) / cellWidth;
        int lines = (spanY + cellHeight - 1) / cellHeight;

        char[,] grid = new char[lines, columns];
        for (int line = 0; line < lines; line++)
        {
            for (int column = 0; column < columns; column++) grid[line, column] = '.';
        }

        foreach (PixelPoint pixel in burned) grid[(pixel.Y - top) / cellHeight, (pixel.X - left) / cellWidth] = '#';
        foreach (CutSegment cut in job.Cuts)
        {
            int dx = cut.To.X - cut.From.X, dy = cut.To.Y - cut.From.Y;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / (cellWidth / 2.0)));
            for (int step = 0; step <= steps; step++)
            {
                int x = cut.From.X + (int)Math.Round(dx * step / (double)steps);
                int y = cut.From.Y + (int)Math.Round(dy * step / (double)steps);
                grid[(y - top) / cellHeight, (x - left) / cellWidth] = '*';
            }
        }

        StringBuilder text = new();
        text.Append($"x {left} to {right}, y {top} to {bottom}, one character = {cellWidth} x {cellHeight} pixels\n");
        for (int line = 0; line < lines; line++)
        {
            for (int column = 0; column < columns; column++) text.Append(grid[line, column]);
            text.Append('\n');
        }
        return text.ToString();
    }
}
