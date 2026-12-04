using MercuryLaser.LightBurn.Api;

namespace MercuryLaser.Tests.LightBurn.Api;

/// <summary>
/// Expected values were produced with the Python snippet in LightBurn's own documentation
/// (hmac.new(secret, str(int(time) // 60), sha256).hexdigest()), not with our code.
/// </summary>
public class LightBurnApiTokenTests
{
    private const string Secret = "aB3dE7fG9hJ1kL5m";

    [Theory]
    [InlineData(1796300000, "f7c9e5a0d68a985e547b4f8e4e4d8873da8c14694f21655c7b88edb3b8dc01a4")]
    [InlineData(1796300060, "09fb6cae8f15abef96afd7d4a29eab7be05ee5823a7c09801e1aaf9ac5a02594")]
    public void Compute_matches_the_method_in_LightBurns_documentation(long unixSeconds, string expected)
    {
        Assert.Equal(expected, LightBurnApiToken.Compute(Secret, DateTimeOffset.FromUnixTimeSeconds(unixSeconds)));
    }

    [Fact]
    public void The_token_stays_the_same_within_a_minute_and_changes_at_the_next()
    {
        string atStart = LightBurnApiToken.Compute(Secret, DateTimeOffset.FromUnixTimeSeconds(1796300040));
        string atEnd = LightBurnApiToken.Compute(Secret, DateTimeOffset.FromUnixTimeSeconds(1796300099));
        string nextMinute = LightBurnApiToken.Compute(Secret, DateTimeOffset.FromUnixTimeSeconds(1796300100));

        Assert.Equal(atStart, atEnd);
        Assert.NotEqual(atStart, nextMinute);
    }

    [Fact]
    public void A_different_secret_gives_a_different_token()
    {
        DateTimeOffset epoch = DateTimeOffset.FromUnixTimeSeconds(0);

        Assert.Equal("bf27ad6a247e258349e363894fc796358955e5d7a3b0a711e29a63d8410a864c",
                     LightBurnApiToken.Compute("other-secret", epoch));
        Assert.NotEqual(LightBurnApiToken.Compute(Secret, epoch), LightBurnApiToken.Compute("other-secret", epoch));
    }

    [Fact]
    public void The_token_does_not_depend_on_the_time_zone()
    {
        DateTimeOffset utc = DateTimeOffset.FromUnixTimeSeconds(1796300000);
        DateTimeOffset denver = utc.ToOffset(TimeSpan.FromHours(-7));

        Assert.Equal(LightBurnApiToken.Compute(Secret, utc), LightBurnApiToken.Compute(Secret, denver));
    }
}
