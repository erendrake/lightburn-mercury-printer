namespace MercuryLaser.Sim.Burning;

/// <summary>
/// A sheet on the table, with what tests on the real laser showed about cutting it. To add one,
/// add an entry to <see cref="All"/> with the settings that were tried and where they are written down.
///
/// Settings are compared by power over speed (both in percent), one pass. That this is what
/// counts is assumed: a weaker, slower line loses more heat to the wood beside it.
/// </summary>
/// <param name="ThroughAt">The weakest line that cut through, or null when none was tried.</param>
/// <param name="MarksAt">The strongest line that was seen only to mark, or null.</param>
/// <param name="Evidence">Where both come from.</param>
public sealed record SheetMaterial(string Name, double? ThroughAt, double? MarksAt, string Evidence)
{
    /// <summary>Slack for a line exactly at a tested setting. The burn map keeps strengths as floats.</summary>
    private const double Rounding = 1e-3;

    public static SheetMaterial BalticBirch3Mm { get; } = new("3 mm Baltic birch", 100 / 3.0, 90 / 10.0,
        "Power 100, speed 3 cut through in one pass, and so did everything slower (experiment 9, reported 2026-12-23). " +
        "Power 90, speed 10 did not, nor did anything weaker (experiment 27, run 2026-12-22, same wood and focus). Nothing in between has been tried.");

    /// <summary>For looking at marks alone.</summary>
    public static SheetMaterial Unknown { get; } = new("Any wood (marks only)", null, null, "Cutting is not judged.");

    public static IReadOnlyList<SheetMaterial> All { get; } = [BalticBirch3Mm, Unknown];

    /// <summary>False when nothing is known about cutting it.</summary>
    public bool IsJudged => ThroughAt is not null || MarksAt is not null;

    /// <param name="strongest">The strongest single pass, as power over speed.</param>
    /// <param name="total">All passes together. Passes adding up to a cut is never taken as proven.</param>
    public CutVerdict Judge(double strongest, double total)
    {
        if (ThroughAt is double through && strongest >= through - Rounding) return CutVerdict.CutsThrough;
        return MarksAt is double marks && total <= marks + Rounding ? CutVerdict.MarksOnly : CutVerdict.NotSure;
    }
}
