using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.MaterialTests;

/// <summary>
/// Filled squares in 3D mode, where each pixel brings its own power. Squares at one speed then
/// share a setting whatever their powers, so a whole grid fits in one job. Experiment 27 step 1
/// burned 81 squares this way on 2026-12-21. The settings are at power 100, where a level means the
/// same power whether the laser takes it as a power of its own or as a share of the setting's.
/// </summary>
internal sealed class ShadedSquares
{
    private const int FullPower = 100;

    private readonly List<Run> _runs = [];
    private readonly List<PenWork> _pens = [];

    /// <summary>One setting for each speed and number of passes, in the order they are first needed.</summary>
    public IReadOnlyList<PenWork> Pens => _pens;

    /// <summary>
    /// Adds a square. Squares beside each other in a row that share a setting are engraved in one go;
    /// rows are engraved in the order they are added.
    /// </summary>
    /// <param name="row">Which row it is in.</param>
    /// <param name="square">Its speed, power and passes.</param>
    /// <param name="outline">Its outline in page pixels.</param>
    public void Add(int row, PenWork square, List<Point2> outline)
    {
        int speed = PenSetting.FromPercent(square.Speed, square.Power).SpeedTenths;
        PenWork? pen = _pens.Find(p => PenSetting.FromPercent(p.Speed, FullPower).SpeedTenths == speed && p.Passes == square.Passes);
        if (pen is null)
        {
            pen = new PenWork
            {
                Name = $"Setting {_pens.Count + 1}", Detail = "Fill 3D", Power = FullPower, Speed = square.Speed,
                SpeedMmPerSecond = square.SpeedMmPerSecond, Passes = square.Passes,
            };
            _pens.Add(pen);
        }

        pen.Fills.Add(new FillRegion([outline], EvenOdd: false));
        Run? run = _runs.Find(r => r.Row == row && r.Pen == pen);
        if (run is null) _runs.Add(run = new Run(row, pen, []));
        run.Squares.Add((outline, (int)Math.Round(square.Power)));
    }

    /// <summary>Writes one job: the squares of the settings in <paramref name="pens"/>, then any lines.</summary>
    public LaserJob Write(LaserSettings settings, string name, IReadOnlyList<PenWork> pens, IReadOnlyList<string> notes, DisplayUnits units, string placement)
    {
        int dpi = settings.Dpi;
        double mmPerPixel = Length.MillimetresPerInch / dpi;
        JobWriter writer = new(dpi, name, [.. pens.Select(p => PenSetting.FromPercent(p.Speed, p.Power))], JobOptions.For(settings.EngraveOrder));
        foreach (Run run in _runs)
        {
            int pen = 0;
            while (pen < pens.Count && pens[pen] != run.Pen) pen++;
            if (pen == pens.Count) continue;                            // in another part
            (int left, int top, GrayBitmap levels) = run.Levels();
            for (int pass = 0; pass < run.Pen.Passes; pass++) writer.EngraveGray(pen + 1, left, top, levels);
        }

        List<PenSummary> summaries = [];
        List<PictureShape> fills = [], lines = [];
        IReadOnlyList<Point2> OnTable(List<Point2> path) => path.Select(p => new Point2(p.X * mmPerPixel, p.Y * mmPerPixel)).ToList();
        for (int i = 0; i < pens.Count; i++)
        {
            PenWork pen = pens[i];
            foreach (List<Point2> path in pen.Cuts)
                writer.CutPath(i + 1, path.Select(p => new PixelPoint((int)Math.Round(p.X), (int)Math.Round(p.Y))).ToList());
            string powers = string.Join(" ", _runs.Where(r => r.Pen == pen).SelectMany(r => r.Squares).Select(s => s.Power).Distinct().Order());
            summaries.Add(new PenSummary(i + 1, pen.Name, pen.Detail, pen.Power, pen.Speed, pen.Passes,
                pen.Cuts.Count > 0 ? $"cut {pen.Cuts.Count} path(s)" : $"{pen.Fills.Count} squares, power {powers}", null, pen.SpeedMmPerSecond));
            fills.AddRange(pen.Fills.Select(f => new PictureShape(i + 1, null, Filled: true, EvenOdd: false, f.Rings.Select(OnTable).ToList())));
            if (pen.Cuts.Count > 0) lines.Add(new PictureShape(i + 1, null, Filled: false, EvenOdd: false, pen.Cuts.Select(OnTable).ToList()));
        }

        double rightMm = fills.Concat(lines).SelectMany(s => s.Outlines).SelectMany(o => o).Max(p => p.X);
        byte[] bytes = writer.Finish(WriterJob.ParkX(settings, rightMm, dpi));
        return WriterJob.Make(settings, bytes, summaries, [.. fills, .. lines], placement, notes) with { Units = units, Warnings = notes };
    }

    /// <summary>The squares of one row that share a setting.</summary>
    private sealed record Run(int Row, PenWork Pen, List<(List<Point2> Outline, int Power)> Squares)
    {
        /// <summary>The squares as one picture of levels, and where its top-left corner goes.</summary>
        public (int Left, int Top, GrayBitmap Levels) Levels()
        {
            List<Point2> all = Squares.SelectMany(s => s.Outline).ToList();
            int left = (int)all.Min(p => p.X), top = (int)all.Min(p => p.Y);
            GrayBitmap levels = new((int)all.Max(p => p.X) - left, (int)all.Max(p => p.Y) - top);
            foreach ((List<Point2> outline, int power) in Squares)
            {
                levels.Fill((int)outline.Min(p => p.X) - left, (int)outline.Min(p => p.Y) - top,
                    (int)outline.Max(p => p.X) - left, (int)outline.Max(p => p.Y) - top, (byte)MercuryMachine.GrayTop(power));
            }

            return (left, top, levels);
        }
    }
}
