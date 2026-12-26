using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Sim.Burning;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Printing;

namespace LaserSim;

/// <summary>
/// The simulated laser. Left: the table, and under it the laser's own panel and the log. Right:
/// the controls that only a simulator has, and what we believe about the laser where nobody is sure.
/// Everything the laser does is in <see cref="VirtualLaser"/>; this shows it and passes time.
/// </summary>
internal sealed class SimForm : Form
{
    public const string ApplicationName = "Laser Simulator";

    private const int SideWidth = 372;
    private const int TickMs = 30;

    /// <summary>The most real time one tick may stand for, so a held-up window does not make the laser jump.</summary>
    private const double LongestTick = 0.25;

    private static readonly int[] TimeRates = [1, 5, 20, 100, 500];

    /// <summary>How fast dad's print server took jobs, by his send log: on a cable, and on wireless before 2026-12-19.</summary>
    private static readonly (string Name, int? BytesPerSecond)[] NetworkSpeeds =
        [("Cable (70 KB/s)", 70_000), ("Wireless (20 KB/s)", 20_000), ("No limit", null)];

    private readonly StartOptions _options;
    private readonly VirtualLaser _laser = new();
    private readonly BedView _bed;
    private readonly LogView _log = new() { Dock = DockStyle.Fill };
    private readonly PanelView _panel;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = TickMs };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ToolTip _tips = new() { AutoPopDelay = 20000 };

    private readonly Label _connection = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
    private readonly Label _status = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
    private readonly Button _power = Key("Laser off");

    private readonly ComboBox _rate = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 4, 8, 4), AccessibleName = "Time" };
    private readonly CheckBox _pause = Tick("Pause time");
    private readonly Button _finish = Key("Finish now");
    private readonly Button _newMaterial = Key("New material");
    private readonly Button _open = Key("Open a job...");
    private readonly CheckBox _byPen = Tick("Color marks by pen");
    private readonly CheckBox _cuts = Tick("Show what cuts through");
    private readonly CheckBox _serverOn = Tick("Print server on");
    private readonly CheckBox _stuck = Tick("Stuck: hangs up on every job");
    private readonly ComboBox _sheet = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 330, Margin = new Padding(0, 4, 8, 4), AccessibleName = "Material" };

    private readonly ComboBox _network = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(0, 4, 8, 4), AccessibleName = "Network speed" };

    private VirtualPrintServer? _server;
    private double _lastTick;

    public SimForm(StartOptions options)
    {
        _options = options;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = $"{ApplicationName} - not a real laser";
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(1340, 960);
        MinimumSize = new Size(1180, 720);
        StartPosition = FormStartPosition.CenterScreen;

        _bed = new BedView(_laser) { Dock = DockStyle.Fill, Margin = new Padding(0) };
        _panel = new PanelView(_laser, ShowLaser) { Margin = new Padding(0) };
        Panel logFrame = new() { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 4, 4), Margin = new Padding(0), BackColor = SystemColors.Window };
        logFrame.Controls.Add(_log);

        TableLayoutPanel page = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2 };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, PanelView.Natural.Width));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, SideWidth));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, PanelView.Natural.Height));
        page.Controls.Add(_bed, 0, 0);
        page.SetColumnSpan(_bed, 2);
        page.Controls.Add(_panel, 0, 1);
        page.Controls.Add(logFrame, 1, 1);
        FlowLayoutPanel side = Side();
        page.Controls.Add(side, 2, 0);
        page.SetRowSpan(side, 2);
        Controls.Add(page);

        WireUp();
        ResumeLayout();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _serverOn.Checked = true;                                       // starts the print server
        foreach (string file in _options.JobFiles) OpenJob(file);
        ShowLaser();
        _timer.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _server?.Dispose();
        base.OnFormClosed(e);
    }

    // ---- building the window ----

    private static Button Key(string text) => new() { Text = text, Size = new Size(162, 38), Margin = new Padding(0, 0, 8, 8) };

    private static CheckBox Tick(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(0, 6, 8, 4) };

    private static Label Heading(string text) => new() { Text = text, AutoSize = true, Font = new Font("Segoe UI", 11f, FontStyle.Bold), Margin = new Padding(0, 10, 0, 6) };

    private static FlowLayoutPanel Pair(Control left, Control right)
    {
        FlowLayoutPanel line = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
        line.Controls.Add(left);
        line.Controls.Add(right);
        return line;
    }

    private FlowLayoutPanel Side()
    {
        _connection.MaximumSize = new Size(SideWidth - 40, 0);
        foreach (int rate in TimeRates) _rate.Items.Add(rate == 1 ? "Real speed" : $"{rate} times faster");
        _rate.SelectedIndex = 0;
        foreach ((string name, int? _) in NetworkSpeeds) _network.Items.Add(name);
        _network.SelectedIndex = 0;
        foreach (SheetMaterial sheet in SheetMaterial.All) _sheet.Items.Add(sheet.Name);
        _sheet.SelectedIndex = 0;
        _cuts.Checked = true;
        _tips.SetToolTip(_sheet, _laser.Sheet.Evidence);
        _tips.SetToolTip(_cuts, "Dark: cuts through. Amber: no test says. Brown: only marks the wood.");
        _tips.SetToolTip(_stuck, "As dad's print server did for three hours on 2026-12-19.");
        _tips.SetToolTip(_network, "How fast the print server takes a job. The speeds are from dad's send log, December 2026.");

        FlowLayoutPanel side = new()
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            Padding = new Padding(16, 10, 0, 10), Margin = new Padding(0),
        };
        side.Controls.Add(Heading("Simulator, not on the real panel"));
        side.Controls.Add(Pair(_rate, _pause));
        side.Controls.Add(Pair(_finish, _power));
        side.Controls.Add(_open);
        side.Controls.Add(_status);
        side.Controls.Add(Heading("Material"));
        side.Controls.Add(_sheet);
        side.Controls.Add(_cuts);
        side.Controls.Add(_byPen);
        side.Controls.Add(_newMaterial);
        side.Controls.Add(Heading("Virtual print server"));
        side.Controls.Add(Pair(_serverOn, _network));
        side.Controls.Add(_stuck);
        side.Controls.Add(_connection);
        side.Controls.Add(Heading("What we are not sure of"));
        foreach (Belief belief in Belief.All) side.Controls.Add(Switch(belief));
        return side;
    }

    /// <summary>A tick box for one belief. The evidence is in its tip.</summary>
    private CheckBox Switch(Belief belief)
    {
        CheckBox box = Tick(belief.Title);
        box.Checked = belief.IsOn(_laser.Beliefs);
        _tips.SetToolTip(box, belief.Evidence);
        box.CheckedChanged += (_, _) =>
        {
            _laser.Beliefs = belief.Set(_laser.Beliefs, box.Checked);
            _log.Add(new RunNote(RunNoteKind.Info, $"{belief.Title}: {(box.Checked ? "yes" : "no")}, from the next Start. {belief.Evidence}"));
        };
        return box;
    }

    private void WireUp()
    {
        _laser.Noted += _log.Add;
        Press(_power, _laser.SwitchPower);
        Press(_finish, _laser.FinishNow);
        Press(_newMaterial, _laser.Material.Clear);
        _open.Click += (_, _) => ChooseJobs();
        _byPen.CheckedChanged += (_, _) => _bed.ShowPens(_byPen.Checked);
        _cuts.CheckedChanged += (_, _) => _bed.ShowCuts(_cuts.Checked);
        _sheet.SelectedIndexChanged += (_, _) => ChangeSheet();
        _stuck.CheckedChanged += (_, _) => SetStuck();
        _serverOn.CheckedChanged += (_, _) => SwitchServer();
        _network.SelectedIndexChanged += (_, _) => SetNetworkSpeed();
        _timer.Tick += (_, _) => PassTime();
    }

    private void Press(Button key, Action action) => key.Click += (_, _) =>
    {
        action();
        ShowLaser();
    };

    // ---- running ----

    private void PassTime()
    {
        double now = _clock.Elapsed.TotalSeconds;
        double passed = Math.Min(now - _lastTick, LongestTick);
        _lastTick = now;
        if (_laser.State != LaserState.Running || _pause.Checked) return;
        _laser.Advance(passed * TimeRates[_rate.SelectedIndex]);
        ShowLaser();
    }

    private void ShowLaser()
    {
        _panel.ShowLaser();
        string status = _laser.Run is JobRun run
            ? $"Left in this job: {VirtualLaser.Clock(run.Seconds - _laser.Seconds)} (an estimate)"
            : $"Table: {(_laser.TableMm == 0 ? "in focus" : $"{Math.Abs(_laser.TableMm):0.0} mm {(_laser.TableMm > 0 ? "below" : "above")} focus")}";
        if (_status.Text != status) _status.Text = status;

        _finish.Enabled = _laser.State == LaserState.Running;
        string power = _laser.State == LaserState.Off ? "Laser on" : "Laser off";
        if (_power.Text != power) _power.Text = power;
        _bed.UpdatePicture();
    }

    // ---- jobs coming in ----

    private void SwitchServer()
    {
        _server?.Dispose();
        _server = null;
        if (_serverOn.Checked)
        {
            try
            {
                _server = new VirtualPrintServer(_options.Queue, _options.Port, JobArrived);
                SetNetworkSpeed();
                SetStuck();
            }
            catch (InvalidOperationException e)
            {
                _log.Add(new RunNote(RunNoteKind.Problem, e.Message));
                _serverOn.Checked = false;                              // comes back here and shows "off"
                return;
            }
        }
        _connection.Text = _server is null
            ? "Off. Laser Send will not get an answer."
            : $"In Laser Send, under Settings:\nAddress: 127.0.0.1\nQueue name: {_server.Queue}\nSend using: LPR" +
              (_server.Port == VirtualPrintServer.DefaultPort ? "" : $"\nPort {_server.Port} (lprPort in pattern.json)");
    }

    private void ChangeSheet()
    {
        _laser.Sheet = SheetMaterial.All[_sheet.SelectedIndex];
        _tips.SetToolTip(_sheet, _laser.Sheet.Evidence);
        _bed.ShowCuts(_cuts.Checked);
    }

    private void SetStuck()
    {
        if (_server is not null) _server.Stuck = _stuck.Checked;
    }

    private void SetNetworkSpeed()
    {
        if (_server is not null) _server.BytesPerSecond = NetworkSpeeds[_network.SelectedIndex].BytesPerSecond;
    }

    /// <summary>Called by the print server on its own thread.</summary>
    private void JobArrived(byte[] job)
    {
        try
        {
            BeginInvoke(() => Receive(job));
        }
        catch (InvalidOperationException)
        {
            // The window closed as the job came in.
        }
    }

    private void Receive(byte[] job)
    {
        _laser.Receive(job);
        ShowLaser();
    }

    private void ChooseJobs()
    {
        using OpenFileDialog dialog = new() { Title = "Put a job in the laser without sending it", Filter = "Laser jobs|*.prn;*.bin;*.prn_|All files|*.*", Multiselect = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        foreach (string file in dialog.FileNames) OpenJob(file);
    }

    private void OpenJob(string file)
    {
        try
        {
            Receive(File.ReadAllBytes(file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log.Add(new RunNote(RunNoteKind.Problem, $"Could not open {file}: {e.Message}"));
        }
    }
}
