namespace MercuryLaser.LightBurn.Api;

/// <summary>The outcome of one look at what LightBurn has open.</summary>
public enum FollowState
{
    /// <summary>LightBurn has a saved file open and we found it on disk.</summary>
    FileFound,

    /// <summary>LightBurn is not open, or its API did not answer.</summary>
    NotRunning,

    /// <summary>LightBurn has nothing open, or a drawing that was never saved.</summary>
    NothingSaved,

    /// <summary>LightBurn named a file, but it could not be found on this computer.</summary>
    FileNotFound,

    /// <summary>LightBurn no longer accepts our secret. Permission has to be asked again.</summary>
    NotAuthorized,

    /// <summary>
    /// More than one LightBurn window is open, so it is not clear which drawing is meant.
    /// Nothing may be sent until all but one are closed.
    /// </summary>
    SeveralWindows,

    /// <summary>Something else went wrong; the message says what.</summary>
    Failed,
}
