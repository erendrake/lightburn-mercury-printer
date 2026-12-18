using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Tests.Support;

/// <summary>Everything <see cref="JobDecoder"/> learned by following a job from start to end.</summary>
internal sealed class DecodedJob
{
    public string Name { get; set; } = "";

    /// <summary>The pens from the header, pen 1 first. Usually 16; 17 for the 17th-pen test.</summary>
    public List<PenSetting> Pens { get; } = [];

    /// <summary>
    /// VS/FS pairs sent after the header, one list per block of pairs in a row
    /// (pen settings sent again partway through the job).
    /// </summary>
    public List<List<PenSetting>> Redefinitions { get; } = [];

    /// <summary>HP-GL shape commands, in order, as written without their semicolon: "CI250".</summary>
    public List<string> Probes { get; } = [];

    /// <summary>True when the first move is a PR from wherever the head is, not an absolute PA.</summary>
    public bool StartsRelative { get; set; }

    /// <summary>
    /// Every command that is not an engraved row, in order, without its semicolon.
    /// Escape sequences start with "ESC": "ESC%A", "PA1229,492", "SP3", "PD500,0".
    /// </summary>
    public List<string> Commands { get; } = [];

    /// <summary>The <c>RS</c> value from the header.</summary>
    public int AirMask { get; set; }

    public List<DecodedRow> Rows { get; } = [];
    public List<CutSegment> Cuts { get; } = [];

    /// <summary>Every SP command's pen number, in order.</summary>
    public List<int> PenSelections { get; } = [];

    /// <summary>Where the head is when the job ends, in machine pixels.</summary>
    public PixelPoint End { get; set; }

    /// <summary>The commands joined back into one string, for checking exact sequences.</summary>
    public string CommandText => string.Join(";", Commands) + ";";

    public IEnumerable<DecodedRow> RowsFor(int pen) => Rows.Where(r => r.Pen == pen);

    public IEnumerable<CutSegment> CutsFor(int pen) => Cuts.Where(c => c.Pen == pen);

    /// <summary>Every burning pixel of a pen, in machine pixels.</summary>
    public HashSet<PixelPoint> BurnedPixels(int pen)
    {
        HashSet<PixelPoint> pixels = [];
        foreach (DecodedRow row in RowsFor(pen))
        {
            foreach (int x in row.BurnedXs()) pixels.Add(new PixelPoint(x, row.Y));
        }
        return pixels;
    }

    /// <summary>The box around a pen's burning pixels, in machine pixels. Right and bottom are inclusive.</summary>
    public (int Left, int Top, int Right, int Bottom) EngravedBounds(int pen)
    {
        HashSet<PixelPoint> pixels = BurnedPixels(pen);
        return (pixels.Min(p => p.X), pixels.Min(p => p.Y), pixels.Max(p => p.X), pixels.Max(p => p.Y));
    }

    /// <summary>The corners a pen's cuts visit, in order, with travel moves left out.</summary>
    public List<PixelPoint> CutPoints(int pen)
    {
        List<PixelPoint> points = [];
        foreach (CutSegment cut in CutsFor(pen))
        {
            if (points.Count == 0 || points[^1] != cut.From) points.Add(cut.From);
            points.Add(cut.To);
        }
        return points;
    }
}
