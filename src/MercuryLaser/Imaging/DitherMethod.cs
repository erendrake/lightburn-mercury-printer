namespace MercuryLaser.Imaging;

/// <summary>How shades of gray become dots that are either burned or not.</summary>
public enum DitherMethod
{
    /// <summary>Burn every pixel darker than middle gray.</summary>
    Threshold,

    /// <summary>A repeating 8 x 8 pattern of thresholds (Bayer). Even, grid-like texture.</summary>
    Ordered,

    /// <summary>Error diffusion to 4 neighbours. Taken to be LightBurn's "Dither".</summary>
    FloydSteinberg,

    /// <summary>Error diffusion to 12 neighbours over three rows. Smooth, soft.</summary>
    Jarvis,

    /// <summary>Like Jarvis with different weights. A little sharper.</summary>
    Stucki,

    /// <summary>Spreads only three quarters of the error. Brighter, more contrast.</summary>
    Atkinson,
}
