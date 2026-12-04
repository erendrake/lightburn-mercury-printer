namespace MercuryLaser.LightBurn.Api;

/// <summary>Why a call to LightBurn's local API did not work.</summary>
public enum LightBurnApiProblem
{
    /// <summary>Nothing answered. LightBurn is closed, or older than 2.2, or busy.</summary>
    NotRunning,

    /// <summary>
    /// LightBurn answered 401. It does not say why: the secret may be revoked, stale, or
    /// paired with a different running copy. The fix is always to pair again.
    /// </summary>
    NotAuthorized,

    /// <summary>The person clicked Deny in LightBurn, or did not answer within 30 seconds.</summary>
    Declined,

    /// <summary>LightBurn answered with something we did not expect.</summary>
    Unexpected,
}
