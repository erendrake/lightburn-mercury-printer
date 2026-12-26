namespace MercuryLaser.Sim.Jobs;

/// <summary>Where a move stood in the laser's queue, for settings that come after it.</summary>
/// <param name="Word">The queue words before it.</param>
/// <param name="SelectWord">The words before the pen selection it runs under.</param>
/// <param name="Stroke">The moves and pen changes before it.</param>
/// <param name="SpeedReset">Whether it runs at the speed <c>ESC %E</c> set.</param>
internal readonly record struct QueuedMove(int Word, int SelectWord, int Stroke, bool SpeedReset);
