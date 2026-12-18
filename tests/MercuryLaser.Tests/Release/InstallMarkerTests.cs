using MercuryLaser.Configuration;
using MercuryLaser.Release;

namespace MercuryLaser.Tests.Release;

/// <summary>
/// The updater closes every Laser Send it finds, so one opened too soon after closing
/// would vanish, maybe while sending. The marker is how a new window knows to wait.
/// </summary>
public sealed class InstallMarkerTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("install-marker-").FullName;
    private DateTimeOffset _now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string MarkerPath => Path.Combine(_folder, "installing.txt");

    private InstallMarker Marker() => new(MarkerPath, () => _now);

    [Fact]
    public void The_old_version_opened_while_the_updater_works_has_to_wait()
    {
        Marker().Write("0.2.0");

        Assert.True(Marker().MustWait("0.1.0", updaterIsRunning: true));
        Assert.True(Marker().MustWait("0.1.0", updaterIsRunning: true));   // and again if he tries again
    }

    [Fact]
    public void Without_a_marker_nothing_waits()
    {
        // The updater program also runs for other reasons, such as starting Laser Send.
        Assert.False(Marker().MustWait("0.1.0", updaterIsRunning: true));
    }

    [Fact]
    public void The_new_version_opens_at_once()
    {
        Marker().Write("0.2.0");

        Assert.False(Marker().MustWait("0.2.0", updaterIsRunning: true));
        Assert.False(File.Exists(MarkerPath));
    }

    [Fact]
    public void After_a_failed_install_the_old_version_still_opens()
    {
        Marker().Write("0.2.0");

        Assert.False(Marker().MustWait("0.1.0", updaterIsRunning: false));
        Assert.False(File.Exists(MarkerPath));
    }

    [Fact]
    public void A_stuck_updater_cannot_lock_anyone_out_for_long()
    {
        Marker().Write("0.2.0");
        _now += InstallMarker.LongestInstall + TimeSpan.FromSeconds(1);

        Assert.False(Marker().MustWait("0.1.0", updaterIsRunning: true));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("0.2.0\nnot a time")]
    public void A_damaged_marker_is_ignored(string content)
    {
        File.WriteAllText(MarkerPath, content);

        Assert.False(Marker().MustWait("0.1.0", updaterIsRunning: true));
    }

    [Fact]
    public void A_marker_that_cannot_be_written_stops_nothing()
    {
        Directory.CreateDirectory(MarkerPath);      // a folder where the file should go

        Marker().Write("0.2.0");

        Assert.False(Marker().MustWait("0.1.0", updaterIsRunning: true));
    }

    [Fact]
    public void It_lives_with_the_settings_not_in_the_folder_the_updater_replaces()
    {
        Assert.Equal(Path.GetDirectoryName(LocalState.DefaultPath), Path.GetDirectoryName(InstallMarker.DefaultPath));
    }
}
