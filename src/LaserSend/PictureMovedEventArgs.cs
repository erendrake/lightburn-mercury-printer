using MercuryLaser.Geometry;

namespace LaserSend;

/// <summary>The work in a <see cref="JobPictureView"/> is being dragged, or was just let go.</summary>
internal sealed class PictureMovedEventArgs(Point2 byMm, bool letGo) : EventArgs
{
    /// <summary>How far it is from where the drag began, in millimetres: right, and toward the front.</summary>
    public Point2 ByMm { get; } = byMm;

    /// <summary>True for the last one, when the mouse button came up.</summary>
    public bool LetGo { get; } = letGo;
}
