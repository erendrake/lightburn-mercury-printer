using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Burning;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace LaserSim;

/// <summary>
/// The table seen from above, front of the laser at the bottom, as in Laser Send: the material
/// with its burn marks, and the head on its rail. Only what changed is drawn again, so it keeps
/// up when time runs fast.
/// </summary>
internal sealed class BedView : Panel
{
    /// <summary>Room beside the table, in millimetres, for the head's run-up and its home.</summary>
    private const double SideMm = 32;
    private const double EndMm = 12;
    private const int LabelRoom = 26;

    private static readonly Color Frame = Color.FromArgb(51, 57, 66);
    private static readonly Color Material = Color.FromArgb(226, 201, 161);
    private static readonly Color Burned = Color.FromArgb(38, 22, 12);
    private static readonly Color CutThrough = Color.FromArgb(24, 28, 36);
    private static readonly Color CutNotSure = Color.FromArgb(245, 158, 11);
    private static readonly Color Rail = Color.FromArgb(150, 148, 163, 184);
    private static readonly Color HeadColor = Color.FromArgb(203, 213, 225);
    private static readonly Color BeamColor = Color.FromArgb(239, 68, 68);
    private static readonly Color Label = Color.FromArgb(203, 213, 225);

    private readonly VirtualLaser _laser;
    private readonly Bitmap _picture;
    private bool _colorByPen;
    private bool _showCuts = true;
    private Point2 _drawnHead;
    private bool _drawnBeam, _drawnPointer;

    public BedView(VirtualLaser laser)
    {
        _laser = laser;
        _picture = new Bitmap(laser.Material.Width, laser.Material.Height, PixelFormat.Format32bppRgb);
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Frame;
        Font = new Font("Segoe UI", 10f);
        Redraw();
    }

    /// <summary>Show each mark in its pen's color, to see the order and which pen did what.</summary>
    public void ShowPens(bool byPen)
    {
        _colorByPen = byPen;
        Redraw();
    }

    /// <summary>Show which lines go through the sheet: dark for yes, amber where no test says.</summary>
    public void ShowCuts(bool show)
    {
        _showCuts = show;
        Redraw();
    }

    /// <summary>Brings the picture up to date with the laser.</summary>
    public void UpdatePicture()
    {
        TableFit fit = Fit();
        if (_laser.Material.TakeChanges() is CellArea changed)
        {
            PutColors(changed);
            Invalidate(OnScreen(fit, changed));
        }
        bool beam = BeamOn;
        if (_laser.Head == _drawnHead && beam == _drawnBeam && _laser.RedBeam == _drawnPointer) return;
        Invalidate(RailArea(fit, _drawnHead));
        Invalidate(RailArea(fit, _laser.Head));
        _drawnHead = _laser.Head;
        _drawnBeam = beam;
        _drawnPointer = _laser.RedBeam;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics graphics = e.Graphics;
        TableFit fit = Fit();
        Point2 corner = fit.ToView((0, 0)), far = fit.ToView((MercuryMachine.TableXmm, MercuryMachine.TableYmm));
        RectangleF table = RectangleF.FromLTRB((float)corner.X, (float)corner.Y, (float)far.X, (float)far.Y);

        graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        // The grid is a hair larger than the table, being whole cells.
        graphics.DrawImage(_picture, table.X, table.Y, (float)(_picture.Width * BurnMap.CellMm * fit.Scale), (float)(_picture.Height * BurnMap.CellMm * fit.Scale));

        using SolidBrush label = new(Label);
        float textHeight = Font.GetHeight(graphics);
        graphics.DrawString("Home corner", Font, label, table.Left, table.Top - (float)(EndMm * fit.Scale) - textHeight);
        const string Front = "Front of the laser";
        SizeF size = graphics.MeasureString(Front, Font);
        graphics.DrawString(Front, Font, label, table.Left + (table.Width - size.Width) / 2, table.Bottom + (float)(EndMm * fit.Scale));

        DrawHead(graphics, fit);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _picture.Dispose();
        base.Dispose(disposing);
    }

    private bool BeamOn => _laser.BeamOn;

    private void DrawHead(Graphics graphics, TableFit fit)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Point2 at = fit.ToView(_laser.Head);
        float x = (float)at.X, y = (float)at.Y;
        float left = (float)fit.ToView((-SideMm, 0)).X, right = (float)fit.ToView((MercuryMachine.TableXmm + SideMm, 0)).X;
        float rail = LogicalToDeviceUnits(5), half = LogicalToDeviceUnits(9), dot = LogicalToDeviceUnits(BeamOn ? 8 : 4);

        using SolidBrush railBrush = new(Rail);
        using Pen headPen = new(_laser.State == LaserState.Off ? Color.Gray : HeadColor, LogicalToDeviceUnits(2));
        using SolidBrush beam = new(BeamOn || _laser.RedBeam ? BeamColor : HeadColor);
        graphics.FillRectangle(railBrush, left, y - half - rail, right - left, rail);
        graphics.DrawRectangle(headPen, x - half, y - half, 2 * half, 2 * half);
        graphics.FillEllipse(beam, x - dot / 2, y - dot / 2, dot, dot);
    }

    private TableFit Fit()
    {
        TableFit whole = TableFit.Inside(ClientSize.Width, ClientSize.Height,
            MercuryMachine.TableXmm + 2 * SideMm, MercuryMachine.TableYmm + 2 * EndMm, LogicalToDeviceUnits(LabelRoom));
        Point2 table = whole.ToView((SideMm, EndMm));
        return new TableFit(whole.Scale, table.X, table.Y);
    }

    private static Rectangle OnScreen(TableFit fit, CellArea area)
    {
        Point2 from = fit.ToView((area.Left * BurnMap.CellMm, area.Top * BurnMap.CellMm));
        Point2 to = fit.ToView((area.Right * BurnMap.CellMm, area.Bottom * BurnMap.CellMm));
        Rectangle exact = Rectangle.FromLTRB((int)from.X, (int)from.Y, (int)Math.Ceiling(to.X), (int)Math.Ceiling(to.Y));
        exact.Inflate(3, 3);                                            // smoothing reaches a little past the cells
        return exact;
    }

    private Rectangle RailArea(TableFit fit, Point2 head)
    {
        int reach = LogicalToDeviceUnits(18);
        return new Rectangle(0, (int)fit.ToView(head).Y - reach, ClientSize.Width, 2 * reach);
    }

    private void Redraw()
    {
        PutColors(new CellArea(0, 0, _picture.Width, _picture.Height));
        Invalidate();
    }

    /// <summary>Copies some cells of the burn map into the picture, as colors.</summary>
    private void PutColors(CellArea area)
    {
        int width = area.Right - area.Left;
        Rectangle part = new(area.Left, area.Top, width, area.Bottom - area.Top);
        BitmapData data = _picture.LockBits(part, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try
        {
            int[] line = new int[width];
            for (int row = area.Top; row < area.Bottom; row++)
            {
                for (int i = 0; i < width; i++) line[i] = ColorOf(area.Left + i, row);
                Marshal.Copy(line, 0, data.Scan0 + (row - area.Top) * data.Stride, width);
            }
        }
        finally
        {
            _picture.UnlockBits(data);
        }
    }

    private int ColorOf(int column, int row)
    {
        int pen = _laser.Material.PenAt(column, row);
        if (pen == 0) return Material.ToArgb();
        if (_showCuts && !_colorByPen)
        {
            CutVerdict? cut = _laser.Material.CutAt(column, row, _laser.Sheet);
            if (cut == CutVerdict.CutsThrough) return CutThrough.ToArgb();
            if (cut == CutVerdict.NotSure) return CutNotSure.ToArgb();
        }
        double dark = _laser.Material.Darkness(column, row);
        Rgb ink = PenPalette.For(pen);
        Color burned = _colorByPen ? Color.FromArgb(ink.R, ink.G, ink.B) : Burned;
        return Color.FromArgb(Mix(Material.R, burned.R, dark), Mix(Material.G, burned.G, dark), Mix(Material.B, burned.B, dark)).ToArgb();
    }

    private static int Mix(byte from, byte to, double part) => (int)Math.Round(from + (to - from) * part);
}
