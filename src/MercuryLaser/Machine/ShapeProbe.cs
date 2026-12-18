namespace MercuryLaser.Machine;

/// <summary>
/// An HP-GL shape command to try on the laser, one per probe. The Mercury's command table
/// in the old driver has only straight moves, so whether the laser knows any of these is
/// a guess until an experiment answers it. See <see cref="JobWriter.Probe"/>.
/// </summary>
public enum ShapeProbe
{
    /// <summary><c>CI</c>: a circle round the head.</summary>
    Circle,

    /// <summary><c>AA</c>: a quarter arc round an absolute centre.</summary>
    ArcAbsolute,

    /// <summary><c>AR</c>: a quarter arc round a centre measured from the head.</summary>
    ArcRelative,

    /// <summary><c>EA</c>: a square outline to an absolute corner.</summary>
    RectangleAbsolute,

    /// <summary><c>ER</c>: a square outline to a corner measured from the head.</summary>
    RectangleRelative,

    /// <summary><c>EW</c>: a quarter wedge (two edges and an arc) round the head.</summary>
    Wedge,

    /// <summary><c>BZ</c>: a quarter circle as one cubic curve, absolute control points.</summary>
    BezierAbsolute,

    /// <summary><c>BR</c>: a quarter circle as one cubic curve, control points measured from the head.</summary>
    BezierRelative,
}
