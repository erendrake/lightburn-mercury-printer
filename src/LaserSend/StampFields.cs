using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using MercuryLaser.Experiments;

namespace LaserSend;

/// <summary>
/// The boxes for experiment 25, the stamp test: the text, its font, the slope of the sides,
/// the depth, and a tick to mirror it. The only numbers dad picks anywhere, at Chris's request,
/// and each comes from a short list with a default.
///
/// <see cref="Edited"/> fires the moment anything changes, so the window can stop a send of
/// the job built for the old values. <see cref="Changed"/> fires when the job should be built
/// again: at once for the lists and the tick, after a short pause for typing, so the job is
/// not rebuilt per letter. While the boxes are turned off (a send is under way) a pending
/// <see cref="Changed"/> is held and fires when they are turned back on.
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

        _font.Items.AddRange(StampDrawing.FontNames.Select(name => (object)name).ToArray());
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
            Edited?.Invoke(this, EventArgs.Empty);
            _typingPause.Stop();
            _typingPause.Start();
        };
        _typingPause.Tick += (_, _) =>
        {
            _typingPause.Stop();
            RaiseChanged();
        };
        _font.SelectedIndexChanged += (_, _) => EditedNow();
        _angle.SelectedIndexChanged += (_, _) => EditedNow();
        _depth.SelectedIndexChanged += (_, _) => EditedNow();
        _mirror.CheckedChanged += (_, _) => EditedNow();
    }

    /// <summary>A field changed, this moment. The job on hand no longer matches the boxes.</summary>
    public event EventHandler? Edited;

    /// <summary>The boxes have settled: build the job again.</summary>
    public event EventHandler? Changed;

    private bool _held;         // a Changed that came due while the boxes were turned off

    /// <summary>Turned off: a typing pause still running is held, not dropped. Turned on: a held change fires.</summary>
    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        if (!Enabled && _typingPause.Enabled)
        {
            _typingPause.Stop();
            _held = true;
        }
        else if (Enabled && _held)
        {
            _held = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The job is being built from the boxes as they are now, so a typing pause still running,
    /// or a change held during a send, is already covered: drop it. Without this a pause that was
    /// running when the step changed would fire after a send and write over its status.
    /// </summary>
    public void Settle()
    {
        _typingPause.Stop();
        _held = false;
    }

    private void EditedNow()
    {
        Edited?.Invoke(this, EventArgs.Empty);
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (!Enabled)
        {
            _held = true;
            return;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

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
