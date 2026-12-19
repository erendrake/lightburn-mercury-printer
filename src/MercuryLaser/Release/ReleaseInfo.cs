namespace MercuryLaser.Release;

/// <summary>
/// What identifies Laser Send. Every installed copy depends on <see cref="PackageId"/> and
/// <see cref="RepositoryUrl"/>: changing either one strands the copies already out there,
/// so a test pins both (decisions D63).
/// </summary>
public static class ReleaseInfo
{
    /// <summary>What the program is called, in its windows and where LightBurn asks whether to let it in.</summary>
    public const string ProgramName = "Laser Send";

    /// <summary>
    /// The name Velopack installs under: %LocalAppData%\MercuryLaserSend. Uninstalling
    /// deletes that whole folder, so it must never be "LaserSend", where the settings
    /// and the send history are kept. .github/workflows/release.yml packs with the same name.
    /// </summary>
    public const string PackageId = "MercuryLaserSend";

    /// <summary>
    /// Where installed copies look for a newer version. They read it without a token, so
    /// the repo has to stay public, and a copy built with this address only ever looks
    /// here, so renaming or moving the repo stops its updates without a word.
    /// </summary>
    public const string RepositoryUrl = "https://github.com/erendrake/lightburn-mercury-printer";
}
