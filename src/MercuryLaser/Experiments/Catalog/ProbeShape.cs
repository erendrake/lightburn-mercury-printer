using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>One shape command of experiment 22, as a step.</summary>
/// <param name="Probe">The command to try.</param>
/// <param name="Word">The word in the job name.</param>
/// <param name="Title">The step title, in dad's words.</param>
/// <param name="Name">The shape in dad's words, as it goes in a sentence.</param>
/// <param name="Command">What the job sends, for Chris.</param>
internal sealed record ProbeShape(ShapeProbe Probe, string Word, string Title, string Name, string Command);
