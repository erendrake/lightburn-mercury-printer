using System.Security.Cryptography;
using System.Text;

namespace MercuryLaser.LightBurn.Api;

/// <summary>
/// The short-lived token LightBurn's API wants on every request:
/// hex(HMAC-SHA256(secret, floor(unix time / 60))). It changes every minute, and
/// LightBurn accepts the current and the previous minute's token.
/// </summary>
public static class LightBurnApiToken
{
    public static string Compute(string secret, DateTimeOffset now)
    {
        long minute = now.ToUnixTimeSeconds() / 60;
        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.ASCII.GetBytes(minute.ToString()));
        return Convert.ToHexStringLower(hash);
    }
}
