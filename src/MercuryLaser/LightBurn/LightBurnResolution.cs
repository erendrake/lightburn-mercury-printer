using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Picks the job resolution from LightBurn's Fill and Image layers, and flags layer settings the
/// Mercury cannot honor (a resolution it does not have, PPI, frequency). See docs/decisions.md D50.
///
/// LightBurn sets resolution per Fill layer as a line interval (DPI = 25.4 / interval), and
/// per Image layer as a DPI. A
/// Mercury job has one resolution for everything in it, chosen from the old driver's list.
/// </summary>
public static class LightBurnResolution
{
    /// <summary>
    /// How far a layer's DPI may be from one of the laser's and still count as that one.
    /// Covers LightBurn's default of 254 DPI (0.1 mm), which is 250 within 1.6%, and the
    /// rounding of an interval typed as DPI (500 DPI is stored as 0.0508 mm).
    /// </summary>
    public const double MatchTolerance = 0.02;

    /// <param name="fillLayers">The Fill, Offset Fill and Image layers that will be engraved.</param>
    /// <param name="fallbackDpi">The settings' resolution, used when nothing is engraved.</param>
    public static ResolutionChoice Choose(IReadOnlyList<LbrnLayer> fillLayers, int fallbackDpi)
    {
        List<string> warnings = [];
        List<(LbrnLayer Layer, double Asked, int Dpi)> asks = [];

        foreach (LbrnLayer layer in fillLayers)
        {
            if (layer.IntervalMm <= 0)
            {
                warnings.Add($"Layer {layer.Name} has a line interval of {layer.IntervalMm:0.####} mm, which is not usable. " +
                             "Its resolution was left out of the choice.");
                continue;
            }
            double asked = Length.MillimetresPerInch / layer.IntervalMm;
            int nearest = Nearest(asked);
            if (!Matches(asked, nearest))
            {
                string setting = IsImage(layer) ? "" : $" (line interval {layer.IntervalMm:0.####} mm)";
                warnings.Add($"Layer {layer.Name} is set to {asked:0} DPI{setting}. " +
                             $"The laser can only engrave at {ChoiceList()} DPI. Used {nearest} DPI. " +
                             "To choose for yourself, set the layer's DPI in LightBurn to one of those and save again.");
            }
            asks.Add((layer, asked, nearest));
        }

        if (asks.Count == 0)
            return new ResolutionChoice(fallbackDpi, $"{fallbackDpi} DPI from the settings (nothing to engrave).", warnings);

        int dpi = asks.Max(a => a.Dpi);
        List<string> coarser = asks.Where(a => a.Dpi < dpi).Select(a => $"{a.Layer.Name} ({a.Asked:0} DPI)").ToList();
        if (coarser.Count > 0)
        {
            warnings.Add($"The laser engraves a whole job at one resolution. Layer(s) {string.Join(", ", coarser)} " +
                         $"will be engraved at {dpi} DPI, the finest asked for. That takes longer and may burn darker.");
        }

        (LbrnLayer Layer, double Asked, int Dpi) source = asks.First(a => a.Dpi == dpi);
        string from = IsImage(source.Layer)
            ? $"layer {source.Layer.Name}'s DPI ({source.Asked:0}"
            : $"layer {source.Layer.Name}'s line interval ({source.Layer.IntervalMm:0.####} mm";
        string description = Matches(source.Asked, dpi) && Math.Abs(source.Asked - dpi) >= 0.5
            ? $"{dpi} DPI, from {from}{(IsImage(source.Layer) ? "" : $" = {source.Asked:0} DPI")}, the nearest the laser has)."
            : $"{dpi} DPI, from {from}).";
        return new ResolutionChoice(dpi, description, warnings);
    }

    /// <summary>
    /// A note for each layer with work that has LightBurn's PPI or frequency switched on.
    /// Every job is sent with the laser's PPI on Auto; we do not know how to send anything else.
    /// </summary>
    public static IEnumerable<string> PulseNotes(IEnumerable<LbrnLayer> layers)
    {
        foreach (LbrnLayer layer in layers)
        {
            if (layer.PpiEnabled)
            {
                yield return $"Layer {layer.Name} has PPI turned on ({layer.Ppi:0}). This program cannot send a PPI " +
                             "to the laser, so it runs with PPI on Auto.";
            }
            if (layer.FrequencyOverridden)
            {
                yield return $"Layer {layer.Name} has a laser frequency set ({layer.FrequencyHz:0} Hz). The Mercury " +
                             "has no frequency setting this program can send, so it was ignored.";
            }
        }
    }

    /// <summary>An Image layer sets its resolution as a DPI; LightBurn shows Fill layers' as a line interval.</summary>
    private static bool IsImage(LbrnLayer layer) => layer.Kind == LayerKind.Image;

    /// <summary>The laser's resolution closest to <paramref name="dpi"/>, by ratio.</summary>
    public static int Nearest(double dpi) =>
        MercuryMachine.DpiChoices.OrderBy(choice => Math.Abs(Math.Log(dpi / choice))).ThenByDescending(c => c).First();

    private static bool Matches(double asked, int choice) => Math.Abs(asked / choice - 1) <= MatchTolerance;

    private static string ChoiceList()
    {
        int[] sorted = [.. MercuryMachine.DpiChoices.OrderByDescending(c => c)];
        return string.Join(", ", sorted[..^1]) + " or " + sorted[^1];
    }
}
