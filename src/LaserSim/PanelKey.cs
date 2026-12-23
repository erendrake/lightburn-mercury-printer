using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LaserSim;

/// <summary>One diamond key of the laser's panel. A pale one is a key we do not know the use of.</summary>
internal sealed class PanelKey : Button
{
    private readonly Color _face;
    private readonly Color _ink;
    private bool _over;

    public PanelKey(string text, Size size, Color face, Color ink)
    {
        Text = text;
        AccessibleName = text.Replace('\n', ' ');
        Size = size;
        _face = face;
        _ink = ink;
        FlatStyle = FlatStyle.Flat;                                     // any other style is drawn by Windows in dark mode, over OnPaint
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _over = true;
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _over = false;
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        graphics.Clear(Parent?.BackColor ?? BackColor);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float right = Width - 2, bottom = Height - 2;
        PointF[] diamond = [new(1, Height / 2f), new(Width / 2f, 1), new(right, Height / 2f), new(Width / 2f, bottom)];
        using SolidBrush face = new(_over ? ControlPaint.Light(_face, 0.3f) : _face);
        using Pen edge = new(Focused ? Color.Black : Color.FromArgb(120, 120, 120), Focused ? 2 : 1);
        graphics.FillPolygon(face, diamond);
        graphics.DrawPolygon(edge, diamond);
        TextRenderer.DrawText(graphics, Text, Font, ClientRectangle, _ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}
