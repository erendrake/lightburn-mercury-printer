using System.Drawing;
using System.Windows.Forms;

namespace LaserSend;

/// <summary>
/// A colored strip that shows one message. The color says what kind of message it is.
/// It can also show how far something has got, as a bar and a percentage beside the message.
/// It carries its own gap to the next thing, so hiding the strip hides the gap too.
/// </summary>
internal sealed class MessageStrip : Panel
{
    /// <summary>Space between the strip and its neighbor.</summary>
    private const int Gap = 8;

    /// <summary>Height for a message that fits on one line.</summary>
    public const int OneLine = 38;

    /// <summary>Height for a message that may wrap onto a second line.</summary>
    public const int TwoLines = 62;

    /// <summary>Height for a longer explanation in a narrow place.</summary>
    public const int ThreeLines = 88;

    private readonly Label _label = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 10, 0),
        UseMnemonic = false,                // file names may contain "&"
    };
    private readonly Label _percentText = new()
    {
        Dock = DockStyle.Right, Width = 72, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, 0, 10, 0),
        Font = Theme.BoldFont, Visible = false,
    };
    private readonly Panel _track = new() { Dock = DockStyle.Bottom, Height = 8, Visible = false };
    private readonly Panel _bar = new() { Dock = DockStyle.Left, Width = 0 };
    private readonly bool _hideWhenEmpty;
    private int _percent;
    private MessageKind _kind = MessageKind.Neutral;

    /// <param name="dock">Top or Bottom. The gap goes on the side facing the middle of the window.</param>
    /// <param name="height">Height of the colored part: <see cref="OneLine"/> or <see cref="TwoLines"/>.</param>
    /// <param name="hideWhenEmpty">Take up no room while there is nothing to say.</param>
    public MessageStrip(DockStyle dock, int height, bool hideWhenEmpty)
    {
        _hideWhenEmpty = hideWhenEmpty;
        Dock = dock;
        Height = height + Gap;
        Padding = dock == DockStyle.Bottom ? new Padding(0, Gap, 0, 0) : new Padding(0, 0, 0, Gap);
        Visible = !hideWhenEmpty;
        _track.Controls.Add(_bar);
        _track.Resize += (_, _) => SizeBar();
        // The last one added takes its edge first: the bar all the way across, then the percentage, then the message.
        Controls.Add(_label);
        Controls.Add(_percentText);
        Controls.Add(_track);
        Recolor();
    }

    public void ShowMessage(string text, MessageKind kind)
    {
        _kind = kind;
        _label.Text = text;
        if (_hideWhenEmpty) Visible = text.Length > 0;
        Recolor();
    }

    /// <summary>Shows the bar and the percentage, 0 to 100, or takes them away when null. The message stays as it is.</summary>
    public void ShowPercent(int? percent)
    {
        _percent = percent ?? 0;
        _percentText.Text = $"{_percent}%";
        _percentText.Visible = _track.Visible = percent is not null;
        SizeBar();
    }

    private void SizeBar() => _bar.Width = _track.ClientSize.Width * _percent / 100;

    /// <summary>Applies the colors again. Called when Windows switches between light and dark.</summary>
    public void Recolor()
    {
        (_label.BackColor, _label.ForeColor) = Theme.ColorsFor(_kind);
        (_percentText.BackColor, _percentText.ForeColor) = (_label.BackColor, _label.ForeColor);
        (_track.BackColor, _bar.BackColor) = (Theme.ProgressTrack, Theme.ProgressBar);
    }
}
