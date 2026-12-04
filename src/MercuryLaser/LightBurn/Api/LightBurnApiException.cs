namespace MercuryLaser.LightBurn.Api;

/// <summary>A call to LightBurn's local API failed. The message is written for the person at the PC.</summary>
public sealed class LightBurnApiException(LightBurnApiProblem problem, string message) : Exception(message)
{
    public LightBurnApiProblem Problem { get; } = problem;
}
