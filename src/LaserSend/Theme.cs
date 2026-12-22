using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Geometry;

namespace LaserSend;

/// <summary>
/// The window's colors and fonts, in one place so they are easy to change.
///
/// The window follows Windows' light or dark setting. Most of it uses Windows' own colors,
/// which switch by themselves. The few colors that are ours (the message strips and the
/// Send button) have a light and a dark version, picked each time they are asked for.
/// </summary>
internal static class Theme
{
    /// <summary>True when Windows, and so this window, is in dark mode.</summary>
    public static bool Dark => Application.IsDarkModeEnabled;

    // ---- Windows' own colors ----

    /// <summary>The thin line under the top bar.</summary>
    public static Color Edge => SystemColors.ControlDark;

    /// <summary>Background of the list and the details box.</summary>
    public static Color PanelBack => SystemColors.Window;
    public static Color PanelText => SystemColors.WindowText;

    /// <summary>The edge of a box to type in, and the edge it gets while it is being typed in.</summary>
    public static Color FieldEdge => SystemColors.ControlDark;
    public static Color FocusEdge => SystemColors.Highlight;

    /// <summary>For things that are there but not in use, such as a pen with no work.</summary>
    public static Color MutedText => SystemColors.GrayText;

    // ---- ours ----

    // The Send button is the one thing that makes the laser do something, so it is green
    // in both light and dark.
    public static Color SendBack => Color.FromArgb(22, 163, 74);
    public static Color SendEdge => Color.FromArgb(21, 128, 61);
    public static Color SendText => Color.White;
    public static Color SendDisabledBack => Dark ? Color.FromArgb(51, 65, 85) : Color.FromArgb(100, 116, 139);
    public static Color SendDisabledText => Dark ? Color.FromArgb(148, 163, 184) : Color.FromArgb(203, 213, 225);

    // How far a send has got: the green of the Send button on a quiet track.
    public static Color ProgressBar => SendBack;
    public static Color ProgressTrack => Dark ? Color.FromArgb(51, 65, 85) : Color.FromArgb(203, 213, 225);

    // The picture from LightBurn is drawn for a white page, so it stays on white in dark mode too.
    public static Color PaperBack => Color.White;
    public static Color PaperCaption => Color.FromArgb(71, 85, 105);

    // The laser's table in the picture of the job: a pale sheet with a darker edge.
    public static Color TableBack => Color.FromArgb(241, 245, 249);
    public static Color TableEdge => Color.FromArgb(100, 116, 139);

    // The mark for the corner LightBurn measures from. A strong purple, on the pale table.
    public static Color OriginMark => Color.FromArgb(147, 51, 234);

    // Sized for someone who would rather not lean in to read. Heights and column widths
    // elsewhere in the window were chosen for these sizes; change them together.
    public static readonly Font BodyFont = new("Segoe UI", 12f);
    public static readonly Font BoldFont = new("Segoe UI", 12f, FontStyle.Bold);
    public static readonly Font SendFont = new("Segoe UI", 18f, FontStyle.Bold);
    public static readonly Font SmallFont = new("Segoe UI", 10f);

    /// <summary>Background and text colors for a message of the given kind.</summary>
    public static (Color Back, Color Text) ColorsFor(MessageKind kind) => (kind, Dark) switch
    {
        (MessageKind.Ready, false) => (Color.FromArgb(219, 234, 254), Color.FromArgb(30, 64, 175)),        // blue
        (MessageKind.Ready, true) => (Color.FromArgb(30, 58, 138), Color.FromArgb(219, 234, 254)),
        (MessageKind.Good, false) => (Color.FromArgb(220, 252, 231), Color.FromArgb(22, 101, 52)),         // green
        (MessageKind.Good, true) => (Color.FromArgb(20, 83, 45), Color.FromArgb(220, 252, 231)),
        (MessageKind.Warning, false) => (Color.FromArgb(254, 243, 199), Color.FromArgb(146, 64, 14)),      // amber
        (MessageKind.Warning, true) => (Color.FromArgb(120, 53, 15), Color.FromArgb(254, 243, 199)),
        (MessageKind.Error, false) => (Color.FromArgb(254, 226, 226), Color.FromArgb(153, 27, 27)),        // red
        (MessageKind.Error, true) => (Color.FromArgb(127, 29, 29), Color.FromArgb(254, 226, 226)),
        _ => (SystemColors.Control, SystemColors.ControlText),                                             // blends in
    };

    public static Color From(Rgb color) => Color.FromArgb(color.R, color.G, color.B);

    /// <summary>
    /// A layer's color made fit to draw on the white picture: colors too pale to see
    /// against white (LightBurn has a white layer) are drawn in mid gray instead.
    /// </summary>
    public static Color OnPaper(Color color)
    {
        double brightness = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
        return brightness > 235 ? Color.FromArgb(148, 163, 184) : color;
    }

    /// <summary>Black or white, whichever is easier to read on the given background.</summary>
    public static Color TextOn(Color background)
    {
        double brightness = 0.299 * background.R + 0.587 * background.G + 0.114 * background.B;
        return brightness > 150 ? Color.Black : Color.White;
    }
}
