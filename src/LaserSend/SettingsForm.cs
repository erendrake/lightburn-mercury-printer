using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Configuration;
using MercuryLaser.Sending;

namespace LaserSend;

/// <summary>
/// The Settings page: where the laser is on the network. Three things, a button to check
/// them, Save and Cancel.
///
/// What is saved goes into this person's own settings on this computer
/// (<see cref="LocalState"/>), not into pattern.json, so installing a newer copy of the
/// program does not lose it. Everything else stays in pattern.json.
/// </summary>
internal sealed class SettingsForm : Form
{
    private const int FieldWidth = 260;
    private const int TextWidth = 440;

    private static readonly string[] MethodNames = ["lpr", "raw"];

    private readonly TextBox _host = new() { Width = FieldWidth };
    private readonly TextBox _queue = new() { Width = FieldWidth };
    private readonly ComboBox _method = new() { Width = FieldWidth, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _check = new() { Text = "Check connection", AutoSize = true, Padding = new Padding(10, 3, 10, 3), Margin = new Padding(3, 18, 3, 8) };
    private readonly MessageStrip _result = new(DockStyle.None, height: 52, hideWhenEmpty: true) { Width = TextWidth };
    private readonly Button _save = new() { Text = "Save", AutoSize = true, Padding = new Padding(16, 3, 16, 3), Font = Theme.BoldFont };
    private readonly Button _cancel = new() { Text = "Cancel", AutoSize = true, Padding = new Padding(10, 3, 10, 3), DialogResult = DialogResult.Cancel };

    private readonly LocalState _state;
    private readonly LaserSettings _fromFile;

    /// <param name="state">This computer's saved settings. Changed and saved when Save is clicked.</param>
    /// <param name="fromFile">The settings file as read, for the values this page does not show (the ports).</param>
    public SettingsForm(LocalState state, LaserSettings fromFile)
    {
        _state = state;
        _fromFile = fromFile;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Laser Send settings";
        Font = Theme.BodyFont;
        ClientSize = new Size(500, 540);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;

        _method.Items.Add("LPR (the usual way)");
        _method.Items.Add("Raw");

        FlowLayoutPanel fields = new()
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(16, 12, 16, 0),
        };
        fields.Controls.Add(Heading("Address of the laser's print server"));
        fields.Controls.Add(_host);
        fields.Controls.Add(Hint("Numbers and dots, like 192.168.1.43. If sending stops working, this is the first thing to check."));
        fields.Controls.Add(Heading("Queue name"));
        fields.Controls.Add(_queue);
        fields.Controls.Add(Hint("It is on the print server's status page and looks like PS-123456-P1."));
        fields.Controls.Add(Heading("Send using"));
        fields.Controls.Add(_method);
        fields.Controls.Add(Hint("Leave this on LPR unless you have been told to change it."));
        fields.Controls.Add(_check);
        fields.Controls.Add(_result);

        // Right to left, so Cancel ends up in the corner with Save beside it.
        FlowLayoutPanel buttons = new()
        {
            Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(12),
        };
        buttons.Controls.Add(_cancel);
        buttons.Controls.Add(_save);

        Controls.Add(fields);
        Controls.Add(buttons);
        AcceptButton = _save;
        CancelButton = _cancel;
        ResumeLayout(performLayout: true);

        ShowCurrentValues();
        _check.Click += async (_, _) => await CheckAsync();
        _save.Click += (_, _) => Save();
    }

    private static Label Heading(string text) =>
        new() { Text = text, AutoSize = true, Font = Theme.BoldFont, Margin = new Padding(3, 12, 3, 3) };

    private static Label Hint(string text) =>
        new() { Text = text, AutoSize = true, MaximumSize = new Size(TextWidth, 0), Margin = new Padding(3, 2, 3, 0) };

    /// <summary>Fills the boxes with what is in use now: the settings file, with anything saved here before on top.</summary>
    private void ShowCurrentValues()
    {
        LaserSettings inUse = new() { Host = _fromFile.Host, LprQueue = _fromFile.LprQueue, SendMethod = _fromFile.SendMethod };
        _state.ApplyTo(inUse);

        _host.Text = inUse.Host;
        _queue.Text = inUse.LprQueue;
        _method.SelectedIndex = inUse.SendMethod.Equals("raw", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }

    private string ChosenMethod => MethodNames[Math.Max(0, _method.SelectedIndex)];

    /// <summary>What is wrong with what has been typed, or null if it can be used.</summary>
    private string? Mistake()
    {
        if (_host.Text.Trim().Length == 0) return "Type the address of the laser's print server.";
        if (_host.Text.Trim().Contains(' ')) return "The address can't have spaces in it.";
        if (ChosenMethod == "lpr" && _queue.Text.Trim().Length == 0) return "Type the queue name. LPR needs it.";
        return null;
    }

    private async Task CheckAsync()
    {
        if (Mistake() is string mistake)
        {
            _result.ShowMessage(mistake, MessageKind.Warning);
            return;
        }

        LaserSettings candidate = new()
        {
            Host = _host.Text.Trim(), SendMethod = ChosenMethod, LprPort = _fromFile.LprPort, RawPort = _fromFile.RawPort,
        };
        _check.Enabled = false;
        _result.ShowMessage("Checking...", MessageKind.Neutral);
        try
        {
            string answer = await Task.Run(() => JobSender.CheckConnection(candidate));
            if (!IsDisposed) _result.ShowMessage(answer, MessageKind.Good);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            if (!IsDisposed) _result.ShowMessage(e.Message, MessageKind.Error);
        }
        finally
        {
            if (!IsDisposed) _check.Enabled = true;
        }
    }

    private void Save()
    {
        if (Mistake() is string mistake)
        {
            _result.ShowMessage(mistake, MessageKind.Warning);
            return;
        }

        _state.Host = _host.Text.Trim();
        _state.LprQueue = _queue.Text.Trim();
        _state.SendMethod = ChosenMethod;
        if (!_state.Save())
        {
            _result.ShowMessage("The settings could not be saved on this computer.", MessageKind.Error);
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
