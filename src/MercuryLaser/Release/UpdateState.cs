namespace MercuryLaser.Release;

/// <summary>How a look for a newer Laser Send came out.</summary>
public enum UpdateState
{
    /// <summary>This copy runs from a build folder or a loose exe, so there is nothing to update.</summary>
    NotInstalled,

    /// <summary>The check worked and there is nothing newer.</summary>
    UpToDate,

    /// <summary>A newer version is downloaded and goes in when the window closes.</summary>
    Ready,

    /// <summary>The check or the download did not work. The activity log has the cause.</summary>
    Failed,
}
