using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Configuration;
using MercuryLaser.Release;
using MercuryLaser.Sending;

namespace LaserSend;

/// <summary>
/// The Settings page: where the laser is on the network (three things, a button that finds
/// the queue name on the print server's own page, a button to check them), the size of the
/// bed in inches, which version this is and a button to look for a newer one, Save and
/// Cancel. The page is as big as what is on it, and grows when the connection check has
/// something to say.
///
/// What is saved goes into this person's own settings on this computer
/// (<see cref="LocalState"/>), not into pattern.json, so installing a newer copy of the
/// program does not lose it. Everything else stays in pattern.json.
/// </summary>
internal sealed class SettingsForm : Form
{
    private const int FieldWidth = 360;
    private const int TextWidth = 560;
    private const int InchWidth = 110;

    private static readonly string[] MethodNames = ["lpr", "raw"];

    private readonly FieldBox _host = new(FieldWidth);
    private readonly FieldBox _queue = new(FieldWidth);
    private readonly Button _find = new() { Text = "Find it for me", Size = new Size(170, 42), Margin = new Padding(10, 3, 3, 3) };
    private readonly FieldBox _bedWidth = new(InchWidth);
    private readonly FieldBox _bedDepth = new(InchWidth);
    private readonly ComboBox _method = new() { Width = FieldWidth, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _check = new() { Text = "Check connection", AutoSize = true, Padding = new Padding(14, 5, 14, 5), Margin = new Padding(3, 22, 3, 10) };
    private readonly MessageStrip _result = new(DockStyle.None, MessageStrip.ThreeLines, hideWhenEmpty: true) { Width = TextWidth };
    private readonly Button _save = new() { Text = "Save", Size = new Size(130, 42), Margin = new Padding(10, 0, 0, 0), Font = Theme.BoldFont };
    private readonly Button _cancel = new() { Text = "Cancel", Size = new Size(130, 42), Margin = new Padding(10, 0, 3, 0), DialogResult = DialogResult.Cancel };
    private readonly Button _sentJobs = new() { Text = "Sent jobs...", Size = new Size(150, 42), Margin = new Padding(0, 0, 40, 0) };

    private readonly Button _checkUpdates = new() { Text = "Check for updates", Size = new Size(190, 42), Margin = new Padding(3, 0, 3, 0) };
    private readonly Label _updateAnswer = new() { Text = $"This is Laser Send {AppVersion.Of(typeof(SettingsForm).Assembly)}.", AutoSize = true, MaximumSize = new Size(TextWidth - 210, 0), Anchor = AnchorStyles.Left, Margin = new Padding(10, 0, 0, 0) };

    private readonly LocalState _state;
    private readonly LaserSettings _fromFile;
    private readonly Func<Task<UpdateResult>> _lookForUpdate;

    /// <param name="state">This computer's saved settings. Changed and saved when Save is clicked.</param>
    /// <param name="fromFile">The settings file as read: what this page shows when nothing was saved here, and the ports.</param>
    /// <param name="lookForUpdate">Gets a newer Laser Send if there is one. The main window's own look, so its note shows too.</param>
    public SettingsForm(LocalState state, LaserSettings fromFile, Func<Task<UpdateResult>> lookForUpdate)
    {
        _state = state;
        _fromFile = fromFile;
        _lookForUpdate = lookForUpdate;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Laser Send settings";
        Font = Theme.BodyFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;                                // the page is exactly as big as its contents
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        _method.Items.Add("LPR (the usual way)");
        _method.Items.Add("Raw");

        Panel rule = new() { Width = TextWidth, Height = 1, Margin = new Padding(3, 20, 3, 16), BackColor = Theme.Edge };

        // Right to left, so Cancel ends up in the corner with Save beside it. Anchored to the
        // right so the pair sits under the right-hand end of the page.
        FlowLayoutPanel buttons = new()
        {
            FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Right, Margin = new Padding(0),
        };
        buttons.Controls.Add(_cancel);
        buttons.Controls.Add(_save);
        buttons.Controls.Add(_sentJobs);

        FlowLayoutPanel page = new()
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(24, 16, 24, 20),
        };
        page.Controls.Add(Words("Where Laser Send finds the laser on your network, and the size of its bed. " +
                                "These are kept on this computer.", top: 0));
        page.Controls.Add(Heading("Address of the laser's print server"));
        page.Controls.Add(_host);
        page.Controls.Add(Words("Numbers and dots, like 192.168.1.43. If sending stops working, this is the first thing to check."));
        // The queue box and its "Find it for me" button share a line.
        FlowLayoutPanel queueLine = new()
        {
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0),
        };
        queueLine.Controls.Add(_queue);
        queueLine.Controls.Add(_find);

        page.Controls.Add(Heading("Queue name"));
        page.Controls.Add(queueLine);
        page.Controls.Add(Words("Find it for me reads it off the print server's own page. To do the same by hand, type the " +
                                "address above into a web browser, click System, and copy the Port Name. It looks like " +
                                "PS-123456-P1. Capital letters matter."));
        page.Controls.Add(Heading("Send using"));
        page.Controls.Add(_method);
        page.Controls.Add(Words("Leave this on LPR unless you have been told to change it."));
        page.Controls.Add(_check);
        page.Controls.Add(_result);

        // The two sizes share a line: [ 25 ] inches wide by [ 18 ] inches deep
        FlowLayoutPanel bedLine = new()
        {
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0),
        };
        bedLine.Controls.Add(_bedWidth);
        bedLine.Controls.Add(BesideBox("inches wide  by"));
        bedLine.Controls.Add(_bedDepth);
        bedLine.Controls.Add(BesideBox("inches deep"));

        page.Controls.Add(Heading("Bed size"));
        page.Controls.Add(bedLine);
        page.Controls.Add(Words("As marked on the laser, like 24 or 24 1/2. Wide is left to right, deep is front to back. " +
                                "The machine in LightBurn must be set to the same size."));
        page.Controls.Add(rule);

        // The version, and after a click the answer, stand beside the button, so the page does not grow.
        FlowLayoutPanel updateLine = new()
        {
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(0, 48), Margin = new Padding(0, 0, 0, 14),
        };
        updateLine.Controls.Add(_checkUpdates);
        updateLine.Controls.Add(_updateAnswer);
        page.Controls.Add(updateLine);
        page.Controls.Add(buttons);

        Controls.Add(page);
        AcceptButton = _save;
        CancelButton = _cancel;
        ResumeLayout(performLayout: true);

        ShowCurrentValues();
        _find.Click += async (_, _) => await FindQueueNameAsync();
        _check.Click += async (_, _) => await CheckAsync();
        _checkUpdates.Click += async (_, _) => await CheckForUpdatesAsync();
        _save.Click += (_, _) => Save();
        _sentJobs.Click += (_, _) => ShowSentJobs();
    }

    /// <summary>Opens the folder with the log of what was sent and the last few jobs, for whoever is helping.</summary>
    private void ShowSentJobs()
    {
        try
        {
            Directory.CreateDirectory(SendLog.DefaultFolder);
            using Process? explorer = Process.Start(new ProcessStartInfo { FileName = SendLog.DefaultFolder, UseShellExecute = true });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
        {
            _result.ShowMessage($"Could not open {SendLog.DefaultFolder}.", MessageKind.Error);
        }
    }

    private static Label Heading(string text) =>
        new() { Text = text, AutoSize = true, Font = Theme.BoldFont, Margin = new Padding(3, 20, 3, 5) };

    /// <summary>A word or two after a box on the same line, level with the typed text.</summary>
    private static Label BesideBox(string text) =>
        new() { Text = text, AutoSize = true, Margin = new Padding(8, 11, 12, 0) };

    private static Label Words(string text, int top = 5) =>
        new() { Text = text, AutoSize = true, MaximumSize = new Size(TextWidth, 0), Margin = new Padding(3, top, 3, 0) };

    /// <summary>Fills the boxes with what is in use now: the settings file, with anything saved here before on top.</summary>
    private void ShowCurrentValues()
    {
        LaserSettings inUse = new()
        {
            Host = _fromFile.Host, LprQueue = _fromFile.LprQueue, SendMethod = _fromFile.SendMethod,
            WorkspaceWidthMm = _fromFile.WorkspaceWidthMm, WorkspaceHeightMm = _fromFile.WorkspaceHeightMm,
        };
        _state.ApplyTo(inUse);

        _bedWidth.Value = BedSize.InchesFromMillimetres(inUse.WorkspaceWidthMm);
        _bedDepth.Value = BedSize.InchesFromMillimetres(inUse.WorkspaceHeightMm);
        _host.Value = inUse.Host;
        _queue.Value = inUse.LprQueue;
        _method.SelectedIndex = inUse.SendMethod.Equals("raw", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }

    private string ChosenMethod => MethodNames[Math.Max(0, _method.SelectedIndex)];

    /// <summary>What is wrong with the address as typed, or null if it can be used.</summary>
    private string? AddressMistake()
    {
        if (_host.Value.Trim().Length == 0) return "Type the address of the laser's print server.";
        if (_host.Value.Trim().Contains(' ')) return "The address can't have spaces in it.";
        return null;
    }

    /// <summary>Reads the queue name off the print server's own web pages and puts it in the box.</summary>
    private async Task FindQueueNameAsync()
    {
        if (AddressMistake() is string mistake)
        {
            _result.ShowMessage(mistake, MessageKind.Warning);
            return;
        }

        string host = _host.Value.Trim();
        _find.Enabled = false;
        _result.ShowMessage("Looking on the print server's page...", MessageKind.Neutral);
        try
        {
            IReadOnlyList<string> names = await Task.Run(() =>
            {
                using QueueNameFinder finder = new();
                return finder.Find(host);
            });
            if (IsDisposed) return;

            switch (names.Count)
            {
                case 1:
                    _queue.Value = names[0];
                    _result.ShowMessage($"Found {names[0]} on the print server's page and filled it in. " +
                                        "Click Check connection to make sure.", MessageKind.Good);
                    break;
                case 0:
                    _result.ShowMessage($"The queue name was not on the page at {host}. Type {host} into a web browser, " +
                                        "click System, and copy the Port Name.", MessageKind.Warning);
                    break;
                default:
                    _result.ShowMessage($"Found more than one: {string.Join(", ", names)}. Type in the one for the laser.",
                                        MessageKind.Warning);
                    break;
            }
        }
        catch (Exception e) when (e is IOException or UriFormatException)
        {
            if (!IsDisposed) _result.ShowMessage(e.Message, MessageKind.Error);
        }
        finally
        {
            if (!IsDisposed) _find.Enabled = true;
        }
    }

    private async Task CheckAsync()
    {
        if (AddressMistake() is string mistake)
        {
            _result.ShowMessage(mistake, MessageKind.Warning);
            return;
        }

        LaserSettings candidate = new()
        {
            Host = _host.Value.Trim(), LprQueue = _queue.Value.Trim(), SendMethod = ChosenMethod,
            LprPort = _fromFile.LprPort, RawPort = _fromFile.RawPort,
        };
        _check.Enabled = false;
        _result.ShowMessage("Checking...", MessageKind.Neutral);
        ActivityLog activity = new(ActivityLog.DefaultPath);
        string target = $"{candidate.Host} ({JobSender.Describe(candidate)})";
        try
        {
            ConnectionCheck check = await Task.Run(() => JobSender.CheckConnection(candidate));
            activity.Write($"Check connection to {target}: {(check.Confirmed ? "confirmed" : "not confirmed")}. {check.Message}");
            // Green only when a print server answered and knew the queue. Anything less is amber.
            if (!IsDisposed) _result.ShowMessage(check.Message, check.Confirmed ? MessageKind.Good : MessageKind.Warning);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            activity.Write($"Check connection to {target} failed: {e.Message}", (e as SendFailedException)?.Detail ?? "");
            if (!IsDisposed) _result.ShowMessage(e.Message, MessageKind.Error);
        }
        finally
        {
            if (!IsDisposed) _check.Enabled = true;
        }
    }

    /// <summary>Looks for a newer Laser Send and says how it went. Installing still waits until the program closes.</summary>
    private async Task CheckForUpdatesAsync()
    {
        _checkUpdates.Enabled = false;
        _updateAnswer.Text = "Looking for a newer version...";
        UpdateResult result = await _lookForUpdate();
        if (IsDisposed) return;         // the page was closed meanwhile; the main window shows what was found

        _updateAnswer.Text = result.Message;
        _checkUpdates.Enabled = true;
    }

    private void Save()
    {
        string? mistake = AddressMistake();
        if (mistake is null && ChosenMethod == "lpr" && _queue.Value.Trim().Length == 0) mistake = "Type the queue name. LPR needs it.";
        double bedWidth = 0, bedDepth = 0;
        mistake ??= BedSize.Read(_bedWidth.Value, _bedDepth.Value, out bedWidth, out bedDepth);
        if (mistake is not null)
        {
            _result.ShowMessage(mistake, MessageKind.Warning);
            return;
        }

        _state.Host = _host.Value.Trim();
        _state.LprQueue = _queue.Value.Trim();
        _state.SendMethod = ChosenMethod;
        _state.BedWidthInches = bedWidth;
        _state.BedDepthInches = bedDepth;
        if (!_state.Save())
        {
            _result.ShowMessage("The settings could not be saved on this computer.", MessageKind.Error);
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
