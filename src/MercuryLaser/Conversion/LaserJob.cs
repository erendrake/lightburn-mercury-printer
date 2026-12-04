namespace MercuryLaser.Conversion;

/// <summary>A finished job, ready to send, and a description of it for a person to read.</summary>
/// <param name="Bytes">Exactly what goes to the laser.</param>
/// <param name="Report">The pen table, size, position and notes, as plain text.</param>
public sealed record LaserJob(byte[] Bytes, string Report)
{
    // The same information as Report, in pieces, for a window that wants to lay it out itself.

    /// <summary>One entry per pen, in pen order.</summary>
    public IReadOnlyList<PenSummary> Pens { get; init; } = [];

    /// <summary>The drawing's size and where it sits on the table, in one sentence.</summary>
    public string Placement { get; init; } = "";

    /// <summary>Things that were skipped or assumed, in plain words.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>
    /// The small picture LightBurn saves inside its project files, as PNG bytes. It shows
    /// the drawing as LightBurn drew it when the file was saved, including layers that are
    /// not sent. Null when the file has none.
    /// </summary>
    public byte[]? Thumbnail { get; init; }
}
