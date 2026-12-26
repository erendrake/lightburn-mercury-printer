using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;

namespace LaserSim;

/// <summary>
/// The laser's own panel, with every key and light where dad's photo of 2026-12-23 has them.
/// Nothing that only a simulator has belongs on it. Keys whose use is not known are pale and
/// say so in the log when pressed.
/// </summary>
internal sealed class PanelView : Panel
{
    /// <summary>The panel's size at 96 DPI. Every place below is measured on the photo at this scale.</summary>
    public static readonly Size Natural = new(566, 346);

    private static readonly Color Plate = Color.FromArgb(214, 208, 190);
    private static readonly Color Gray = Color.FromArgb(108, 108, 108);
    private static readonly Color Red = Color.FromArgb(170, 30, 45);
    private static readonly Color Pale = Color.FromArgb(226, 221, 206);
    private static readonly Color PaleInk = Color.FromArgb(150, 145, 130);
    private static readonly Color Ink = Color.FromArgb(70, 68, 60);
    private static readonly Color LightOff = Color.FromArgb(45, 45, 45);

    private static readonly Size KeySize = new(74, 53);
    private static readonly Size ArrowSize = new(42, 40);

    private readonly VirtualLaser _laser;
    private readonly Action<RunNote> _log;
    private readonly Action _pressed;
    private readonly Label _screen = new()
    {
        Font = new Font("Consolas", 14f, FontStyle.Bold), BackColor = Color.FromArgb(158, 214, 32), ForeColor = Color.FromArgb(28, 40, 12),
        TextAlign = ContentAlignment.MiddleCenter, BorderStyle = BorderStyle.FixedSingle, UseMnemonic = false, AccessibleName = "The laser's screen",
    };

    private bool _powerLight, _laserLight;

    /// <param name="log">Where a key without a known use says so.</param>
    /// <param name="pressed">Called after every key.</param>
    public PanelView(VirtualLaser laser, Action<RunNote> log, Action pressed)
    {
        _laser = laser;
        _log = log;
        _pressed = pressed;
        Size = Natural;
        MinimumSize = Natural;
        BackColor = Plate;
        ForeColor = Ink;
        Font = new Font("Segoe UI", 7f, FontStyle.Bold);
        DoubleBuffered = true;

        _screen.SetBounds(52, 40, 250, 104);
        Controls.Add(_screen);

        Key("SPEED", 49, 234, Gray, () => laser.PressChange(PanelField.Speed));
        Key("POWER", 123, 234, Gray, () => laser.PressChange(PanelField.Power));
        Unknown("RED\nBEAM", 197, 234, KeySize);
        Key("NEXT\nFILE", 271, 234, Gray, laser.PressNextFile);
        Unknown("FUNCTION", 86, 290, KeySize);
        Key("DEL\nFILE", 160, 290, Gray, laser.PressDelete);
        Key("RESUME", 234, 290, Gray, laser.PressResume);
        Key("PAUSE", 308, 290, Gray, laser.PressPause);
        Key("ENTER", 408, 240, Red, laser.PressEnter);
        Key("START/\nSTOP", 408, 300, Red, laser.PressStartStop);

        Arrow("ESC", 374, 118, laser.PressEscape);
        Arrow("\u25B2", 414, 78, () => laser.PressArrow(1));
        Arrow("\u25BC", 414, 158, () => laser.PressArrow(-1));
        Unknown("\u25B6", 454, 118, ArrowSize);
        Unknown("UP", 512, 176, KeySize);
        Unknown("AUTO\nFOCUS", 512, 240, KeySize);
        Unknown("DOWN", 512, 304, KeySize);
    }

    /// <summary>Brings the screen and the lights up to date.</summary>
    public void ShowLaser()
    {
        string text = string.Join("\n", PanelDisplay.Read(_laser).Select(line => line.PadRight(PanelDisplay.Width)));
        if (_screen.Text != text) _screen.Text = text;
        bool power = _laser.State != LaserState.Off, beam = _laser.BeamOn;
        if (power == _powerLight && beam == _laserLight) return;
        _powerLight = power;
        _laserLight = beam;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        // The door is always shut here. That the LASER light follows the beam is assumed.
        Light(e.Graphics, "DOOR\nOPEN", 456, 56, LightOff);
        Light(e.Graphics, "POWER", 512, 56, _powerLight ? Color.FromArgb(120, 230, 0) : LightOff);
        Light(e.Graphics, "LASER", 512, 112, _laserLight ? Color.FromArgb(240, 40, 30) : LightOff);
    }

    private void Light(Graphics graphics, string name, int x, int y, Color color)
    {
        int size = LogicalToDeviceUnits(12), middle = LogicalToDeviceUnits(x), top = LogicalToDeviceUnits(y);
        using SolidBrush brush = new(color);
        graphics.FillEllipse(brush, middle - size / 2, top - size / 2, size, size);
        int height = LogicalToDeviceUnits(30), width = LogicalToDeviceUnits(60);
        TextRenderer.DrawText(graphics, name, Font, new Rectangle(middle - width / 2, top - size / 2 - height - 2, width, height), Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
    }

    private void Key(string text, int x, int y, Color face, Action press) => Add(new PanelKey(text, KeySize, face, Color.White), x, y, press);

    private void Arrow(string text, int x, int y, Action press) => Add(new PanelKey(text, ArrowSize, Pale, Red), x, y, press);

    private void Unknown(string text, int x, int y, Size size) => Add(new PanelKey(text, size, Pale, PaleInk), x, y,
        () => _log(new RunNote(RunNoteKind.Guess, $"The key {(text == "\u25B6" ? "right arrow" : text.Replace('\n', ' '))} does nothing here: nobody has written down what the real one does.")));

    private void Add(PanelKey key, int x, int y, Action press)
    {
        key.Location = new Point(x - key.Width / 2, y - key.Height / 2);
        key.Click += (_, _) =>
        {
            press();
            _pressed();
        };
        Controls.Add(key);
    }
}
