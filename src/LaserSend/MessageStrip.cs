using System.Drawing;
using System.Windows.Forms;

namespace LaserSend;

/// <summary>
/// A colored strip that shows one message. The color says what kind of message it is.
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
    private readonly bool _hideWhenEmpty;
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
        Controls.Add(_label);
        Recolor();
    }

    public void ShowMessage(string text, MessageKind kind)
    {
        _kind = kind;
        _label.Text = text;
        if (_hideWhenEmpty) Visible = text.Length > 0;
        Recolor();
    }

    /// <summary>Applies the colors again. Called when Windows switches between light and dark.</summary>
    public void Recolor() => (_label.BackColor, _label.ForeColor) = Theme.ColorsFor(_kind);
}
