using MercuryLaser.Machine;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Sim.Burning;

/// <summary>
/// The material on the table, as a grid of how much each spot has been burned. Going over a
/// spot again adds up.
///
/// How dark a burn looks is a guess: power over speed, and for lines the speed the head really
/// has there, so short lines and corners come out darker. It is scaled so that settings Chris found
/// good on wood come out about half dark (fills at power 40, speed 50; scored lines at power 45,
/// speed 10) and the outlines of experiment 4 run from faint to dark. It is for comparing marks
/// in one job, not for picking settings.
/// </summary>
public sealed class BurnMap
{
    /// <summary>100 to the inch: whole pixels at most of the laser's resolutions, so fills come out even.</summary>
    public const double CellMm = 0.254;

    // Power (percent) over speed (percent) that burns to about 63% dark.
    private const double FillStrength = 0.9;
    private const double LineStrength = 4.0;

    /// <summary>Back at a cell after cutting further than this is another pass, not the same line carrying on.</summary>
    private const double NewPassMm = 3;

    private readonly float[] _burn;
    private readonly byte[] _pens;

    // Lines only, for judging cuts: power over speed of the strongest pass, and of all passes.
    private readonly float[] _strongest;
    private readonly float[] _total;
    private readonly double[] _seenAt;  // how far the head had cut when it was last at a cell
    private double _cut;                // how far the head has cut, in millimetres

    public BurnMap()
    {
        Width = (int)Math.Ceiling(MercuryMachine.TableXmm / CellMm);
        Height = (int)Math.Ceiling(MercuryMachine.TableYmm / CellMm);
        _burn = new float[Width * Height];
        _pens = new byte[Width * Height];
        _strongest = new float[Width * Height];
        _total = new float[Width * Height];
        _seenAt = new double[Width * Height];
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>The cells changed since <see cref="TakeChanges"/> was last called, or null.</summary>
    private CellArea? _changed;

    /// <summary>How dark a cell is: 0 untouched, 1 black.</summary>
    public double Darkness(int column, int row) => 1 - Math.Exp(-_burn[row * Width + column]);

    /// <summary>The pen that burned a cell last, or 0.</summary>
    public int PenAt(int column, int row) => _pens[row * Width + column];

    /// <summary>How dark the material is at a place on the table, in millimetres. 0 off the table.</summary>
    public double DarknessAt(double xMm, double yMm)
    {
        int column = (int)Math.Floor(xMm / CellMm), row = (int)Math.Floor(yMm / CellMm);
        return column < 0 || row < 0 || column >= Width || row >= Height ? 0 : Darkness(column, row);
    }

    /// <summary>What the lines through a cell did to a sheet, or null when there are none.</summary>
    public CutVerdict? CutAt(int column, int row, SheetMaterial sheet)
    {
        int at = row * Width + column;
        return _total[at] == 0 || !sheet.IsJudged ? null : sheet.Judge(_strongest[at], _total[at]);
    }

    /// <summary>What has changed since the last call, so the window only draws that again.</summary>
    public CellArea? TakeChanges()
    {
        CellArea? changed = _changed;
        _changed = null;
        return changed;
    }

    /// <summary>A new piece of material.</summary>
    public void Clear()
    {
        Array.Clear(_burn);
        Array.Clear(_pens);
        Array.Clear(_strongest);
        Array.Clear(_total);
        _changed = new CellArea(0, 0, Width, Height);
    }

    /// <summary>Burns the part of a move between two distances from its start, in millimetres.</summary>
    public void Burn(MotionStep step, double from, double to, LaserBeliefs beliefs)
    {
        if (to <= from) return;
        if (step.Kind == MotionKind.Engrave) BurnRow(step, from, to, beliefs.GrayIsShareOfPen);
        if (step.Kind == MotionKind.Cut) BurnLine(step, from, to, beliefs.PowerFollowsSpeed && step.RampAsked);
    }

    private void BurnRow(MotionStep step, double from, double to, bool grayIsShareOfPen)
    {
        EngravedRow row = step.Row!;
        double fullPower = row.Gray && !grayIsShareOfPen ? 100 : step.PowerPercent;
        double strength = fullPower / Math.Max(step.SpeedPercent, MotionPlanner.SlowestEngravingTenths / 10.0) / FillStrength;
        if (strength <= 0) return;

        // A pixel burns when the head passes its middle, so pieces of a row never burn one twice.
        bool rightward = step.To.X > step.From.X;
        double pitch = row.PitchMm, length = step.Length;
        double low = rightward ? from : length - to, high = rightward ? to : length - from;
        int first = Math.Max(0, (int)Math.Ceiling(low / pitch - 0.5));
        int end = Math.Min(row.PixelCount, (int)Math.Ceiling(high / pitch - 0.5));
        double left = Math.Min(step.From.X, step.To.X) / CellMm, top = step.From.Y / CellMm, size = pitch / CellMm;

        for (int i = first; i < end; i++)
        {
            double level = row.Level(i);
            if (level > 0) AddSquare(left + i * size, top, size, level * strength, step.Pen);
        }
    }

    /// <summary>Lines are drawn three cells wide (0.76 mm). A real cut is narrower, but would be hard to see.</summary>
    /// <param name="ramp">The power drops with the head's speed, so every millimetre gets what the setting says.</param>
    private void BurnLine(MotionStep step, double from, double to, bool ramp)
    {
        if (step.PowerPercent <= 0) return;
        ramp &= step.SpeedPercent >= MotionPlanner.SlowestEngravingTenths / 10.0;

        int parts = Math.Max(1, (int)Math.Ceiling((to - from) / (CellMm / 2)));
        double part = (to - from) / parts;
        for (int i = 0; i < parts; i++)
        {
            double along = from + (i + 0.5) * part;
            double speed = ramp || step.Profile is null ? step.SpeedPercent : step.Profile.SpeedAt(along) / MercuryMachine.TopSpeedMmPerSecond * 100;
            float share = (float)(step.PowerPercent / speed / LineStrength * part / (3 * CellMm));
            Geometry.Point2 at = step.PointAt(along);
            int column = (int)Math.Floor(at.X / CellMm), row = (int)Math.Floor(at.Y / CellMm);
            _cut += part;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    Add(column + dx, row + dy, share, step.Pen);
                    AddPass(column + dx, row + dy, (float)(step.PowerPercent / step.SpeedPercent));
                }
            }
        }
        if (!ramp && step.Profile is not null && to >= step.Length) BurnStop(step);
    }

    /// <summary>
    /// What the head burns while it stands still at the end of a line that stops. That the laser stays on
    /// there is likely from firmware 2.28, not seen (docs/firmware/motion.md).
    /// </summary>
    private void BurnStop(MotionStep step)
    {
        double seconds = step.EndSeconds - step.StartSeconds - step.Profile!.Seconds;
        if (seconds <= 1e-9) return;
        double asIfMm = seconds * MercuryMachine.TopSpeedMmPerSecond / 100;
        float share = (float)(step.PowerPercent * asIfMm / LineStrength / (3 * CellMm));
        int column = (int)Math.Floor(step.To.X / CellMm), row = (int)Math.Floor(step.To.Y / CellMm);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++) Add(column + dx, row + dy, share, step.Pen);
        }
    }

    /// <summary>Counts a line through a cell once, however many small pieces it comes in.</summary>
    private void AddPass(int column, int row, float strength)
    {
        if (column < 0 || row < 0 || column >= Width || row >= Height) return;
        int at = row * Width + column;
        if (_total[at] == 0 || _cut - _seenAt[at] > NewPassMm) _total[at] += strength;
        _strongest[at] = Math.Max(_strongest[at], strength);
        _total[at] = Math.Max(_total[at], _strongest[at]);
        _seenAt[at] = _cut;
    }

    /// <summary>Spreads one job pixel over the cells it covers, by area. Positions are in cells.</summary>
    private void AddSquare(double left, double top, double size, double strength, int pen)
    {
        for (int row = (int)Math.Floor(top); row < top + size; row++)
        {
            double high = Math.Min(row + 1, top + size) - Math.Max(row, top);
            if (high <= 1e-9) continue;
            for (int column = (int)Math.Floor(left); column < left + size; column++)
            {
                double wide = Math.Min(column + 1, left + size) - Math.Max(column, left);
                if (wide > 1e-9) Add(column, row, (float)(strength * wide * high), pen);
            }
        }
    }

    private void Add(int column, int row, float burn, int pen)
    {
        if (column < 0 || row < 0 || column >= Width || row >= Height) return;
        int at = row * Width + column;
        _burn[at] += burn;
        _pens[at] = (byte)pen;
        _changed = _changed is CellArea area ? area.With(column, row) : new CellArea(column, row, column + 1, row + 1);
    }
}
