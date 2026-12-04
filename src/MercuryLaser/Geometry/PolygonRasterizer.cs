namespace MercuryLaser.Geometry;

/// <summary>Turns filled outlines into pixels.</summary>
public static class PolygonRasterizer
{
    /// <summary>
    /// Scanline fill. Sets the bit for every pixel whose center is inside the shape.
    /// </summary>
    /// <param name="bitmap">Where to draw. Pixels are only ever set, never cleared.</param>
    /// <param name="left">Page X of the bitmap's first column.</param>
    /// <param name="top">Page Y of the bitmap's first row.</param>
    /// <param name="rings">Outlines in page pixels. Each is treated as closed.</param>
    /// <param name="evenOdd">
    /// True: a ring inside another makes a hole. False: "nonzero", where only rings
    /// drawn in the opposite direction make holes.
    /// </param>
    public static void Fill(MonoBitmap bitmap, int left, int top,
                            IReadOnlyList<IReadOnlyList<Point2>> rings, bool evenOdd)
    {
        List<(double X1, double Y1, double X2, double Y2)> edges = [];
        foreach (IReadOnlyList<Point2> ring in rings)
            for (int i = 0; i < ring.Count; i++)
            {
                Point2 a = ring[i];
                Point2 b = ring[(i + 1) % ring.Count];        // filled shapes are closed, whether or not they say so
                if (a.Y != b.Y) edges.Add((a.X, a.Y, b.X, b.Y));
            }
        if (edges.Count == 0) return;

        int firstRow = Math.Max(0, (int)Math.Floor(edges.Min(e => Math.Min(e.Y1, e.Y2)) - top));
        int lastRow = Math.Min(bitmap.Height - 1, (int)Math.Ceiling(edges.Max(e => Math.Max(e.Y1, e.Y2)) - top));
        List<(double X, int Direction)> crossings = [];

        for (int row = firstRow; row <= lastRow; row++)
        {
            double y = top + row + 0.5;                       // the row's pixel centers
            crossings.Clear();
            foreach ((double x1, double y1, double x2, double y2) in edges)
            {
                bool crossesThisRow = (y1 <= y) != (y2 <= y);
                if (crossesThisRow)
                    crossings.Add((x1 + (y - y1) * (x2 - x1) / (y2 - y1), y2 > y1 ? 1 : -1));
            }
            if (crossings.Count < 2) continue;
            crossings.Sort((p, q) => p.X.CompareTo(q.X));

            int winding = 0;
            for (int k = 0; k + 1 < crossings.Count; k++)
            {
                winding += crossings[k].Direction;
                bool inside = evenOdd ? k % 2 == 0 : winding != 0;
                if (!inside) continue;
                int from = Math.Max(0, (int)Math.Ceiling(crossings[k].X - 0.5) - left);
                int to = Math.Min(bitmap.Width - 1, (int)Math.Ceiling(crossings[k + 1].X - 0.5) - 1 - left);
                bitmap.SetRun(row, from, to);
            }
        }
    }
}
