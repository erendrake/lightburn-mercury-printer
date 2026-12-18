namespace MercuryLaser.Machine;

/// <summary>
/// Choices about how a job is written that are not part of the drawing. Every property
/// defaults to what the old driver wrote, so a default instance changes nothing.
/// </summary>
public sealed record JobOptions
{
    /// <summary>The job's default options.</summary>
    public static readonly JobOptions Default = new();

    /// <summary>The default options with rows sent in this engrave order: front to back is <see cref="BottomUp"/>.</summary>
    public static JobOptions For(EngraveOrder order) => Default.With(order);

    /// <summary>These options with rows sent in this engrave order, on top of any other choices.</summary>
    public JobOptions With(EngraveOrder order) =>
        order == EngraveOrder.FrontToBack ? this with { BottomUp = true } : this;

    /// <summary>
    /// The <c>RS</c> value: bit (pen - 1) is set when that pen runs with air while engraving.
    /// 65535 is all 16 pens on, as the old driver writes it.
    /// </summary>
    public int AirMask { get; init; } = 65535;

    /// <summary>
    /// Every engraved row runs left to right. After a row the head comes back and down in
    /// one combined move, laser off, the form the capture uses to skip blank bands. After an
    /// area's last row the head stays at that row's right end. False: each row starts from
    /// the end nearer the head, as the old driver does.
    /// </summary>
    public bool OneDirection { get; init; }

    /// <summary>
    /// Send every row (1), every second row (2) or every fourth row (4) of a picture, at
    /// full detail along X. The head moves down this many rows between rows sent. Any
    /// other value is refused by <see cref="JobWriter"/>.
    /// </summary>
    public int RowStep { get; init; } = 1;

    /// <summary>
    /// Send a picture's rows from the last to the first, moving up between rows. The rows
    /// sent are the same as top down. How the old driver writes bottom up is not known;
    /// this form is a guess.
    /// </summary>
    public bool BottomUp { get; init; }

    /// <summary>
    /// Multiplies the run-up padding on each side of an engraved row, 0.25 to 1.0. The
    /// result is rounded and never below one byte. Values outside the range are refused
    /// by <see cref="JobWriter"/>.
    /// </summary>
    public double RunUpScale { get; init; } = 1.0;

    /// <summary>
    /// Start the job where the head is, not at the table's corner: the first move is a
    /// <c>PR</c> measured from the head, with no machine X offset. Read from the driver's
    /// start switch; not run on the laser. Line work only: <see cref="JobWriter"/> refuses
    /// fill work, a park at the end, and shape probes in such a job.
    /// </summary>
    public bool RelativeStart { get; init; }

    /// <summary>
    /// <c>VS;FS;</c> pairs written after the usual 16, for the 17th-pen test. With one extra
    /// pair <see cref="JobWriter"/> accepts pen 17. Empty (the default) writes the usual 16.
    /// </summary>
    public IReadOnlyList<PenSetting> ExtraHeaderPens { get; init; } = [];
}
