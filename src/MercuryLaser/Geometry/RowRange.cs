namespace MercuryLaser.Geometry;

/// <summary>A run of whole rows of a bitmap.</summary>
/// <param name="First">The first row, counted from the top.</param>
/// <param name="Count">How many rows.</param>
public readonly record struct RowRange(int First, int Count);
