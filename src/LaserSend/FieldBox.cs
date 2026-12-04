using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace LaserSend;

/// <summary>
/// A box to type one line into, drawn by us instead of by Windows: a thin edge all the
/// way round, which turns into a thicker one in Windows' highlight color while the box
/// is being typed in. (Windows' own text box marks that with a colored underline.)
///
/// It is three layers: this panel is the edge, the panel inside it is the background,
/// and a borderless text box sits in that.
/// </summary>
internal sealed class FieldBox : Panel
{
    private const int EdgeWidth = 1;
    private const int FocusEdgeWidth = 2;
    private const int SidePadding = 10;
    private const int TopPadding = 9;

    private readonly Panel _inside = new() { Dock = DockStyle.Fill };
    private readonly TextBox _text = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Top };

    public FieldBox(int width)
    {
        Width = width;
        Height = 42;
        _inside.Controls.Add(_text);
        Controls.Add(_inside);

        _text.Enter += (_, _) => ShowEdge(typing: true);
        _text.Leave += (_, _) => ShowEdge(typing: false);
        _inside.Click += (_, _) => _text.Focus();       // a click beside the text still lands in the box
        ShowEdge(typing: false);
    }

    /// <summary>What has been typed.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]     // not a designer property (WFO1000)
    public string Value
    {
        get => _text.Text;
        set => _text.Text = value;
    }

    /// <summary>
    /// The edge grows inward, so the box stays the same size and the text does not move.
    /// </summary>
    private void ShowEdge(bool typing)
    {
        int edge = typing ? FocusEdgeWidth : EdgeWidth;
        int side = LogicalToDeviceUnits(SidePadding) - edge;
        Padding = new Padding(edge);
        _inside.Padding = new Padding(side, LogicalToDeviceUnits(TopPadding) - edge, side, 0);

        BackColor = typing ? Theme.FocusEdge : Theme.FieldEdge;
        _inside.BackColor = Theme.PanelBack;
        _text.BackColor = Theme.PanelBack;
        _text.ForeColor = Theme.PanelText;
    }
}
