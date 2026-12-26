namespace MercuryLaser.Sim.Burning;

/// <summary>What a line does to a sheet of material, as far as tests on the real laser can say.</summary>
public enum CutVerdict
{
    /// <summary>No stronger than a line that was seen to mark the sheet and not cut it.</summary>
    MarksOnly,

    /// <summary>Between the two, or it takes several passes. No test says.</summary>
    NotSure,

    /// <summary>At least as strong as a line that was seen to cut through.</summary>
    CutsThrough,
}
