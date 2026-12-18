using MercuryLaser.Release;

namespace MercuryLaser.Tests.Release;

public class UpdateResultTests
{
    [Fact]
    public void Ready_names_the_version_and_says_when_it_goes_in()
    {
        Assert.Equal("Laser Send 0.1.1 is ready. It will be installed when you close Laser Send.",
                     UpdateResult.Ready("0.1.1").Message);
    }

    [Fact]
    public void A_failed_check_never_reads_like_being_up_to_date()
    {
        Assert.Equal("You have the newest version.", UpdateResult.UpToDate.Message);
        Assert.Equal("Could not get updates. Is this PC on the internet?", UpdateResult.Failed.Message);
    }

    [Fact]
    public void A_copy_that_was_not_installed_says_so()
    {
        Assert.Equal("This copy was not installed, so it can't update itself.", UpdateResult.NotInstalled.Message);
    }

    [Fact]
    public void Only_a_ready_update_has_a_version()
    {
        Assert.Equal("0.1.1", UpdateResult.Ready("0.1.1").Version);
        Assert.Null(UpdateResult.UpToDate.Version);
        Assert.Null(UpdateResult.Failed.Version);
        Assert.Null(UpdateResult.NotInstalled.Version);
    }
}
