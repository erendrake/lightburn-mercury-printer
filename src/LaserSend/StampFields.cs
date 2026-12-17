using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using MercuryLaser.Experiments;

namespace LaserSend;

/// <summary>
/// The boxes for experiment 25, the stamp test: the text, its font, the slope of the sides,
/// the depth, and a tick to mirror it. The only numbers dad picks anywhere, at Chris's request,
/// and each comes from a short list with a default. <see cref="Changed"/> fires when any of
/// them changes; typing waits for a short pause first, so the job is not rebuilt per letter.
/// </summary>
internal sealed class StampFields : FlowLayoutPanel
{
    private const string DefaultText = "TEST";
    private const int TypingPauseMs = 400;

    private readonly TextBox _text = new() { Text = DefaultText, Width = 220, Margin = new Padding(0, 3, 16, 6) };
    private readonly ComboBox _font = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, MaxDropDownItems = 20, Margin = new Padding(0, 3, 16, 6) };
    private readonly ComboBox _angle = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70, Margin = new Padding(0, 3, 16, 6) };
    private readonly ComboBox _depth = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70, Margin = new Padding(0, 3, 16, 6) };
    private readonly CheckBox _mirror = new() { Text = "Mirror for a stamp", AutoSize = true, Margin = new Padding(0, 5, 0, 6) };
    private readonly System.Windows.Forms.Timer _typingPause = new() { Interval = TypingPauseMs };

    public StampFields()
    {
        Dock = DockStyle.Top;
        AutoSize = true;
        WrapContents = true;
        Padding = new Padding(0, 4, 0, 8);

        _font.Items.AddRange(FontFamily.Families.Select(family => (object)family.Name).ToArray());
        int standard = _font.FindStringExact(StampDrawing.DefaultFontName);
        _font.SelectedIndex = standard >= 0 ? standard : (_font.Items.Count > 0 ? 0 : -1);

        foreach (double angle in StampShoulder.AngleChoices) _angle.Items.Add(angle.ToString("0.#", CultureInfo.CurrentCulture));
        _angle.SelectedIndex = IndexOf(StampShoulder.AngleChoices, StampShoulder.DefaultAngleDegrees);
        foreach (double depth in StampShoulder.DepthChoices) _depth.Items.Add(depth.ToString("0.#", CultureInfo.CurrentCulture));
        _depth.SelectedIndex = IndexOf(StampShoulder.DepthChoices, StampShoulder.DefaultDepthMm);

        Add("Text:", _text);
        Add("Font:", _font);
        Add("Angle (degrees):", _angle);
        Add("Depth (mm):", _depth);
        Controls.Add(_mirror);

        _text.TextChanged += (_, _) =>
        {
            _typingPause.Stop();
            _typingPause.Start();
        };
        _typingPause.Tick += (_, _) =>
        {
            _typingPause.Stop();
            Changed?.Invoke(this, EventArgs.Empty);
        };
        _font.SelectedIndexChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        _angle.SelectedIndexChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        _depth.SelectedIndexChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        _mirror.CheckedChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Any field changed.</summary>
    public event EventHandler? Changed;

    /// <summary>The text as typed, spaces at the ends left out.</summary>
    public string StampText => _text.Text.Trim();

    /// <summary>The font picked, or the default font's name when none is.</summary>
    public string FontName => _font.SelectedItem as string ?? StampDrawing.DefaultFontName;

    public double AngleDegrees => StampShoulder.AngleChoices[Math.Max(0, _angle.SelectedIndex)];

    public double DepthMm => StampShoulder.DepthChoices[Math.Max(0, _depth.SelectedIndex)];

    public bool Mirror => _mirror.Checked;

    /// <summary>A label and its box, kept together when the row wraps.</summary>
    private void Add(string label, Control box)
    {
        FlowLayoutPanel pair = new() { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        pair.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(0, 6, 6, 0), UseMnemonic = false });
        pair.Controls.Add(box);
        Controls.Add(pair);
    }

    private static int IndexOf(IReadOnlyList<double> choices, double value)
    {
        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i] == value) return i;
        }

        return 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _typingPause.Dispose();
        base.Dispose(disposing);
    }
}
