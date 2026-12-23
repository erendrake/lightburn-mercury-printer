using MercuryLaser.Geometry;

namespace MercuryLaser.Conversion;

/// <summary>A finished job, ready to send, and a description of it for a person to read.</summary>
/// <param name="Bytes">Exactly what goes to the laser.</param>
/// <param name="Report">The pen table, size, position and notes, as plain text.</param>
public sealed record LaserJob(byte[] Bytes, string Report)
{
    // The same information as Report, in pieces, for a window that wants to lay it out itself.

    /// <summary>The units the report and notes give speeds and sizes in: LightBurn's, when they were known.</summary>
    public DisplayUnits Units { get; init; } = DisplayUnits.Default;

    /// <summary>One entry per pen, in pen order.</summary>
    public IReadOnlyList<PenSummary> Pens { get; init; } = [];

    /// <summary>The drawing's size and where it sits on the table, in one sentence.</summary>
    public string Placement { get; init; } = "";

    /// <summary>
    /// Which corner of the table the drawing's numbers are measured from, in one sentence.
    /// Empty when that does not apply (a printout, the test pattern).
    /// </summary>
    public string Origin { get; init; } = "";

    /// <summary>Everything worth saying about how the file was read, in plain words.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>
    /// The notes that mean the job may not be what the person expects: something was
    /// skipped, changed, or cannot be trusted. Always a part of <see cref="Notes"/>.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>What the job will do, laid out on the table. Null for jobs not made from a drawing.</summary>
    public JobPicture? Picture { get; init; }

    /// <summary>
    /// For one job of a test that several jobs draw on the same piece: the back right corner of
    /// the whole test, in millimetres from the laser's home corner, so the piece asked for holds
    /// all of it. Null when the job is the whole of its own work.
    /// </summary>
    public Point2? TestBackRightMm { get; init; }

    /// <summary>
    /// The small picture LightBurn saves inside its project files, as PNG bytes. It shows
    /// the drawing as LightBurn drew it when the file was saved, including layers that are
    /// not sent. Null when the file has none, and when the job is not of the page LightBurn
    /// was showing when the file was saved (the picture shows only that page).
    /// </summary>
    public byte[]? Thumbnail { get; init; }

    /// <summary>
    /// The pages of a LightBurn file with more than one, and which page this job is. Null for
    /// a file with one page and for jobs not made from a LightBurn file.
    /// </summary>
    public DrawingPages? Pages { get; init; }
}
