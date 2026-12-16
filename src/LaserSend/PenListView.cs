using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Conversion;

namespace LaserSend;

/// <summary>
/// The list of what the laser will do: one row per pen, with the LightBurn layer's own
/// color in the first column so it can be matched to the drawing at a glance.
/// </summary>
internal sealed class PenListView : ListView
{
    /// <summary>
    /// The last column is never squeezed narrower than this. Kept small: a floor wider than
    /// the room left brings the sideways scroll bar back, which is worse than a clipped cell.
    /// </summary>
    private const int NarrowestWorkColumn = 120;

    private IReadOnlyList<PenSummary> _shown = [];
    private SpeedUnit _speedUnit = SpeedUnit.MillimetresPerSecond;

    public PenListView()
    {
        View = View.Details;
        HeaderStyle = ColumnHeaderStyle.Nonclickable;
        BorderStyle = BorderStyle.FixedSingle;
        FullRowSelect = false;
        Font = Theme.BodyFont;

        Columns.Add("Pen", 66);
        Columns.Add("Layer", 156);
        Columns.Add("Mode", 96);
        Columns.Add("Power", 86, HorizontalAlignment.Right);
        Columns.Add(SpeedUnit.MillimetresPerSecond.Label, 96, HorizontalAlignment.Right);
        Columns.Add("Speed %", 96, HorizontalAlignment.Right);
        Columns.Add("Passes", 92, HorizontalAlignment.Right);
        Columns.Add("What it will do", 340);
    }

    /// <summary>Shows the pens, with real speeds in <paramref name="speedUnit"/> (LightBurn's units).</summary>
    public void ShowPens(IReadOnlyList<PenSummary> pens, SpeedUnit speedUnit)
    {
        _shown = pens;
        _speedUnit = speedUnit;
        BeginUpdate();
        Columns[SpeedColumn].Text = speedUnit.Label;
        Items.Clear();
        foreach (PenSummary pen in pens) Items.Add(RowFor(pen));
        EndUpdate();
    }

    /// <summary>Applies the colors again. Called when Windows switches between light and dark.</summary>
    public void Recolor() => ShowPens(_shown, _speedUnit);

    /// <summary>The column holding the real speed: after Pen, Layer, Mode and Power.</summary>
    private const int SpeedColumn = 4;

    /// <summary>
    /// Keeps the last column as wide as the room that is left, so the list has no
    /// sideways scroll bar and no empty strip on the right.
    /// </summary>
    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        if (Columns.Count == 0) return;         // still being built

        int others = 0;
        for (int i = 0; i < Columns.Count - 1; i++) others += Columns[i].Width;
        int room = Math.Max(NarrowestWorkColumn, ClientSize.Width - others);
        ColumnHeader last = Columns[Columns.Count - 1];
        if (last.Width != room) last.Width = room;
    }

    private static ListViewItem RowFor(PenSummary pen)
    {
        // Each cell gets its own colors, so only the first one carries the layer color.
        ListViewItem row = new($"  {pen.Number}") { UseItemStyleForSubItems = false };
        if (pen.Color is not null)
        {
            Color layerColor = Theme.From(pen.Color.Value);
            row.BackColor = layerColor;
            row.ForeColor = Theme.TextOn(layerColor);
        }

        Color textColor = pen.IsUsed ? Theme.PanelText : Theme.MutedText;
        string[] cells = [pen.Name, pen.Kind, $"{pen.Power:0.#}", pen.SpeedIn(_speedUnit), $"{pen.Speed:0.#}", $"{pen.Passes}", pen.Work];
        foreach (string cell in cells) row.SubItems.Add(cell).ForeColor = textColor;
        return row;
    }
}
