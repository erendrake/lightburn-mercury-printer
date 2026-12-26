using System.Drawing;
using System.Windows.Forms;

namespace LaserSend;

/// <summary>Asks for the name to save a material test under.</summary>
internal sealed class PresetNameForm : Form
{
    private readonly TextBox _name = new() { Width = 360, Margin = new Padding(3, 6, 3, 16) };

    public PresetNameForm(string name)
    {
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Save preset";
        Font = Theme.BodyFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _name.Text = name;

        Button save = new() { Text = "Save", Size = new Size(120, 40), DialogResult = DialogResult.OK, Font = Theme.BoldFont };
        Button cancel = new() { Text = "Cancel", Size = new Size(120, 40), DialogResult = DialogResult.Cancel };
        FlowLayoutPanel buttons = new() { AutoSize = true, Margin = Padding.Empty };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        FlowLayoutPanel page = new()
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(20, 16, 20, 16),
        };
        page.Controls.Add(new Label { Text = "Name, for example \"3 mm birch, cutting\":", AutoSize = true });
        page.Controls.Add(_name);
        page.Controls.Add(buttons);
        Controls.Add(page);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public string PresetName => _name.Text.Trim();
}
