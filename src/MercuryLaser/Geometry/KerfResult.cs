namespace MercuryLaser.Geometry;

/// <summary>What <see cref="KerfOffset"/> made of a set of cut paths.</summary>
/// <param name="Paths">The paths to cut, in the order they came in.</param>
/// <param name="Open">How many paths were open. They have no inside, so they are unchanged.</param>
/// <param name="Crossing">How many outlines cross over themselves. Only their outside edge is cut.</param>
/// <param name="Vanished">How many outlines were too small or thin to leave anything after the move.</param>
public sealed record KerfResult(IReadOnlyList<Subpath> Paths, int Open, int Crossing, int Vanished);
