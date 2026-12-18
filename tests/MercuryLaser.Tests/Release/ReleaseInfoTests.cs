using MercuryLaser.Configuration;
using MercuryLaser.Release;
using MercuryLaser.Sending;

namespace MercuryLaser.Tests.Release;

public class ReleaseInfoTests
{
    [Fact]
    public void Uninstalling_cannot_delete_the_settings_or_send_history()
    {
        // Velopack installs to, and on uninstall deletes, %LocalAppData%\{PackageId}.
        string installRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ReleaseInfo.PackageId) + Path.DirectorySeparatorChar;

        Assert.Equal("MercuryLaserSend", ReleaseInfo.PackageId);
        Assert.False(SendLog.DefaultFolder.StartsWith(installRoot, StringComparison.OrdinalIgnoreCase));
        Assert.False(LocalState.DefaultPath.StartsWith(installRoot, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Updates_come_from_this_repo()
    {
        // Installed copies only ever look here, so changing it strands them.
        Assert.Equal("https://github.com/erendrake/lightburn-mercury-printer", ReleaseInfo.RepositoryUrl);
    }
}
