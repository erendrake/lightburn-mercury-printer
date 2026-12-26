namespace MercuryLaser.MaterialTests;

/// <summary>The rows or the columns of a material test: how many, what changes, and from what to what.</summary>
/// <param name="Count">How many rows or columns.</param>
/// <param name="Param">What changes along them.</param>
/// <param name="Min">The lowest value: mm/s, percent, or a number of passes.</param>
/// <param name="Max">The highest value.</param>
/// <param name="SizeMm">The height of a row, or the width of a column.</param>
public sealed record MaterialTestAxis(int Count, MaterialTestParam Param, double Min, double Max, double SizeMm);
