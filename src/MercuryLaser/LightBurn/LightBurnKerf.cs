using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>Applies a Line layer's Kerf Offset and says what it could not do. See docs/decisions.md D67.</summary>
internal static class LightBurnKerf
{
    /// <summary>The layer's outlines, moved by its kerf offset. Unchanged when it has none.</summary>
    public static IReadOnlyList<Subpath> Apply(LbrnLayer layer, int dpi, DistanceUnit unit, List<string> notes)
    {
        if (layer.KerfMm == 0) return layer.Paths;

        string kerf = unit.WriteFine(layer.KerfMm);
        KerfResult result = KerfOffset.Apply(layer.Paths, layer.KerfMm);
        if (result.Open > 0)
        {
            notes.Add($"Layer {layer.Name}: {result.Open} open shape(s) have no inside or outside, so the kerf offset of " +
                      $"{kerf} was not used on them. They are cut on the drawn line.");
        }
        if (result.Crossing > 0)
        {
            notes.Add($"Layer {layer.Name}: {result.Crossing} shape(s) cross over themselves. With the kerf offset of {kerf}, " +
                      "only their outside edge is cut. Look closely at the picture of the job.");
        }
        if (result.Vanished > 0)
        {
            notes.Add($"Layer {layer.Name}: {result.Vanished} shape(s) are too small for the kerf offset of {kerf}. Skipped.");
        }

        double stepMm = Length.MillimetresPerInch / dpi;
        if (Math.Abs(layer.KerfMm) < stepMm)
        {
            notes.Add($"Layer {layer.Name}: the kerf offset of {kerf} is smaller than one step of the laser at {dpi} DPI " +
                      $"({unit.WriteFine(stepMm)}), so some edges may not move by the full amount.");
        }
        return result.Paths;
    }

    /// <summary>For the "Read as" line: the layers whose cuts were moved, or nothing.</summary>
    public static string Describe(IEnumerable<LbrnLayer> sent, DistanceUnit unit)
    {
        List<string> moved = sent.Where(l => l.Kind == LayerKind.Line && l.KerfMm != 0)
            .Select(l => $"{l.Name} {unit.WriteFine(Math.Abs(l.KerfMm))} {(l.KerfMm > 0 ? "outward" : "inward")}").ToList();
        return moved.Count == 0 ? "" : $" Kerf offset: {string.Join(", ", moved)} (holes the other way).";
    }
}
