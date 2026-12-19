using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>Decides the order of a job's cuts, so that a piece stays put until everything inside it is done (decisions D61).</summary>
internal static class CutPlanner
{
    /// <summary>
    /// Every cut path, placed on the page, in the order to cut. Paths inside a closed outline
    /// come before it, so a piece does not move or drop out before everything inside it is
    /// done. Paths that are equally deep keep their order: pen order, then as drawn.
    /// </summary>
    public static List<CutItem> Plan(IReadOnlyList<PenWork> pens, Point2 shift, CutOrder order)
    {
        List<CutItem> listed = [];
        for (int i = 0; i < pens.Count; i++)
        {
            foreach (List<Point2> path in pens[i].Cuts) listed.Add(new CutItem(i + 1, JobBuilder.Place(path, shift), 0));
        }

        return order switch
        {
            CutOrder.AsListed => listed,
            CutOrder.InnerFirst => DeepestFirst(listed),
            _ => [.. listed.GroupBy(c => c.Pen).SelectMany(DeepestFirst)],
        };
    }

    /// <summary>Counts how deep each path sits among these paths, and puts the deepest first. The sort is stable.</summary>
    private static List<CutItem> DeepestFirst(IEnumerable<CutItem> group)
    {
        List<CutItem> items = [.. group];
        int[] depths = CutNesting.Depths([.. items.Select(c => (IReadOnlyList<Point2>)c.Path)]);
        return [.. items.Select((c, k) => c with { Depth = depths[k] }).OrderByDescending(c => c.Depth)];
    }

    /// <summary>The cuts split where the pen changes, so each run can be repeated for its passes.</summary>
    public static IEnumerable<List<CutItem>> RunsOfOnePen(List<CutItem> cuts)
    {
        List<CutItem> run = [];
        foreach (CutItem cut in cuts)
        {
            if (run.Count > 0 && run[0].Pen != cut.Pen)
            {
                yield return run;
                run = [];
            }
            run.Add(cut);
        }
        if (run.Count > 0) yield return run;
    }

    /// <summary>
    /// A note for each layer whose outline is cut before something inside it. That piece
    /// may move or drop before the work inside it is done. One note per pair of layers.
    /// </summary>
    public static List<string> OutlinesCutTooEarly(List<CutItem> cuts, IReadOnlyList<PenWork> pens)
    {
        HashSet<(int Outer, int Inner)> seen = [];
        List<string> found = [];
        for (int a = 0; a < cuts.Count; a++)
        {
            if (!CutNesting.IsClosed(cuts[a].Path)) continue;
            for (int b = a + 1; b < cuts.Count; b++)
            {
                if (!CutNesting.Surrounds(cuts[a].Path, cuts[b].Path) || !seen.Add((cuts[a].Pen, cuts[b].Pen))) continue;
                string outer = pens[cuts[a].Pen - 1].Name, inner = pens[cuts[b].Pen - 1].Name;
                found.Add(cuts[a].Pen == cuts[b].Pen
                    ? $"Layer {outer} cuts an outline before the lines inside it, so the piece may move before they are done. " +
                      "In LightBurn, turn on Cut inner shapes first in Optimization Settings."
                    : $"Layer {outer} cuts around lines of layer {inner} before {inner} runs, so the piece may move before they are done. " +
                      $"In LightBurn, drag {inner} above {outer} in the Cuts / Layers list.");
            }
        }
        return found;
    }
}
