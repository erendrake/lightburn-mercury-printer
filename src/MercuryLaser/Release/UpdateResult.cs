namespace MercuryLaser.Release;

/// <summary>
/// What a look for a newer Laser Send found. "Nothing newer" and "could not look" are kept
/// apart, so that someone who asks is never told they are up to date when nobody knows.
/// </summary>
public sealed record UpdateResult
{
    public static readonly UpdateResult NotInstalled = new(UpdateState.NotInstalled, null);
    public static readonly UpdateResult UpToDate = new(UpdateState.UpToDate, null);
    public static readonly UpdateResult Failed = new(UpdateState.Failed, null);

    private UpdateResult(UpdateState state, string? version)
    {
        State = state;
        Version = version;
    }

    public UpdateState State { get; }

    /// <summary>The version waiting to be installed. Null unless the state is Ready.</summary>
    public string? Version { get; }

    /// <summary>The answer for the person who clicked Check for updates.</summary>
    public string Message => State switch
    {
        UpdateState.Ready => $"Laser Send {Version} is ready. It will be installed when you close Laser Send.",
        UpdateState.UpToDate => "You have the newest version.",
        UpdateState.NotInstalled => "This copy was not installed, so it can't update itself.",
        _ => "Could not get updates. Is this PC on the internet?",
    };

    public static UpdateResult Ready(string version) => new(UpdateState.Ready, version);
}
