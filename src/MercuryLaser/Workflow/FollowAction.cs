namespace MercuryLaser.Workflow;

/// <summary>What the window should do with the drawing after a look at LightBurn.</summary>
public enum FollowAction
{
    /// <summary>Leave what is on screen.</summary>
    None,

    /// <summary>Load the file LightBurn has open: it is another one, or it was saved again.</summary>
    Open,

    /// <summary>Show the same file again, in LightBurn's new units.</summary>
    ShowAgain,

    /// <summary>LightBurn no longer accepts our permission: forget it, stop following, and ask again next time.</summary>
    ForgetPermission,
}
