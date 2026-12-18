using MercuryLaser.Release;

namespace MercuryLaser.Tests.Release;

public class AppVersionTests
{
    [Theory]
    [InlineData("0.4.0+3f2a9c1", "0.4.0")]
    [InlineData("0.4.1-PullRequest12.3+sha.3f2a9c1", "0.4.1-PullRequest12.3")]
    [InlineData("0.0.0-dev", "0.0.0-dev")]
    [InlineData("", "0.0.0-dev")]
    [InlineData(null, "0.0.0-dev")]
    public void Display_drops_the_commit_and_falls_back_to_dev(string? informational, string expected)
    {
        Assert.Equal(expected, AppVersion.Display(informational));
    }
}
