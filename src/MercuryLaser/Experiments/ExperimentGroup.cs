namespace MercuryLaser.Experiments;

/// <summary>The section of the experiments list an experiment appears under.</summary>
public enum ExperimentGroup
{
    /// <summary>Things worth running on any day.</summary>
    Everyday,

    /// <summary>Tests that measure the laser itself.</summary>
    MeasuringTheMachine,

    /// <summary>Tests of how fills behave.</summary>
    FillSettings,

    /// <summary>Tests that only run when Chris asks for them.</summary>
    OnlyWhenChrisAsks,

    /// <summary>Rubber stamp jobs.</summary>
    Stamps,
}
