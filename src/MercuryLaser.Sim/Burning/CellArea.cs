namespace MercuryLaser.Sim.Burning;

/// <summary>A block of cells in a <see cref="BurnMap"/>. Right and Bottom are just outside it.</summary>
public readonly record struct CellArea(int Left, int Top, int Right, int Bottom)
{
    /// <summary>This block grown to hold one more cell.</summary>
    public CellArea With(int column, int row) => new(
        Math.Min(Left, column), Math.Min(Top, row), Math.Max(Right, column + 1), Math.Max(Bottom, row + 1));
}
