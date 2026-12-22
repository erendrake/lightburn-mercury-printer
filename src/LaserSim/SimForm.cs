using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Printing;

namespace LaserSim;

/// <summary>
/// The simulated laser. Left: the table and the log. Right: the laser's panel, the controls
/// that only a simulator has, and what we believe about the laser where nobody is sure.
/// Everything the laser does is in <see cref="VirtualLaser"/>; this shows it and passes time.
/// </summary>
internal sealed class SimForm : Form
{
    public const string ApplicationName = "Laser Simulator";

    private const int SideWidth = 372;
    private const int TickMs = 30;

    /// <summary>The most real time one tick may stand for, so a held-up window does not make the laser jump.</summary>
    private const double LongestTick = 0.25;

    private static readonly Color StartColor = Color.FromArgb(22, 163, 74);
    private static readonly Color StopColor = Color.FromArgb(185, 28, 28);
    private static readonly Color IdleKey = Color.FromArgb(100, 116, 139);

    private static readonly int[] TimeRates = [1, 5, 20, 100, 500];

    /// <summary>How fast dad's print server took jobs, by his send log: on a cable, and on wireless before 2026-12-19.</summary>
    private static readonly (string Name, int? BytesPerSecond)[] NetworkSpeeds =
        [("Cable (70 KB/s)", 70_000), ("Wireless (20 KB/s)", 20_000), ("No limit", null)];

    private readonly StartOptions _options;
    private readonly VirtualLaser _laser = new();
    private readonly BedView _bed;
    private readonly LogView _log = new() { Dock = DockStyle.Fill };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = TickMs };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ToolTip _tips = new() { AutoPopDelay = 20000 };

    private readonly Label _connection = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
    private readonly Label _screen = new() { Font = new Font("Consolas", 14f, FontStyle.Bold), BackColor = Color.FromArgb(20, 36, 28), ForeColor = Color.FromArgb(134, 239, 172), Padding = new Padding(10, 8, 10, 8), Margin = new Padding(0, 0, 0, 8), UseMnemonic = false };
    private readonly Label _air = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
    private readonly Button _start = Key("Start");
    private readonly Button _stop = Key("Stop");
    private readonly Button _up = Key("Previous job");
    private readonly Button _down = Key("Next job");
    private readonly Button _delete = Key("Delete job");
    private readonly Button _power = Key("Laser off");

    private readonly ComboBox _rate = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 4, 8, 4), AccessibleName = "Time" };
    private readonly CheckBox _pause = Tick("Pause time");
    private readonly Button _finish = Key("Finish now");
    private readonly Button _newMaterial = Key("New material");
    private readonly Button _open = Key("Open a job...");
    private readonly CheckBox _byPen = Tick("Color marks by pen");
    private readonly CheckBox _serverOn = Tick("Print server on");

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
        ClientSize = new Size(1320, 920);
        MinimumSize = new Size(900, 640);
        StartPosition = FormStartPosition.CenterScreen;

        _bed = new BedView(_laser) { Dock = DockStyle.Fill, Margin = new Padding(0) };
        Panel logFrame = new() { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 4, 4), Margin = new Padding(0), BackColor = SystemColors.Window };
        logFrame.Controls.Add(_log);

        TableLayoutPanel page = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, SideWidth));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));
        page.Controls.Add(_bed, 0, 0);
        page.Controls.Add(logFrame, 0, 1);
        FlowLayoutPanel side = Side();
        page.Controls.Add(side, 1, 0);
        page.SetRowSpan(side, 2);
        Controls.Add(page);

        WireUp();
        ResumeLayout();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _screen.Size = new Size(_start.Parent!.Width, _screen.Font.Height * PanelDisplay.Lines + _screen.Padding.Vertical);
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
        foreach (Button key in new[] { _start, _stop })
        {
            key.FlatStyle = FlatStyle.Flat;
            key.ForeColor = Color.White;
            key.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            key.Height = 48;
        }
        _connection.MaximumSize = new Size(SideWidth - 40, 0);
        foreach (int rate in TimeRates) _rate.Items.Add(rate == 1 ? "Real speed" : $"{rate} times faster");
        _rate.SelectedIndex = 0;
        foreach ((string name, int? _) in NetworkSpeeds) _network.Items.Add(name);
        _network.SelectedIndex = 0;
        _tips.SetToolTip(_network, "How fast the print server takes a job. The speeds are from dad's send log, December 2026.");

        FlowLayoutPanel side = new()
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            Padding = new Padding(16, 10, 0, 10), Margin = new Padding(0),
        };
        side.Controls.Add(Heading("Laser panel"));
        side.Controls.Add(_screen);
        side.Controls.Add(_air);
        side.Controls.Add(Pair(_start, _stop));
        side.Controls.Add(Pair(_up, _down));
        side.Controls.Add(Pair(_delete, _power));
        side.Controls.Add(Heading("Simulator"));
        side.Controls.Add(Pair(_rate, _pause));
        side.Controls.Add(Pair(_finish, _newMaterial));
        side.Controls.Add(_open);
        side.Controls.Add(_byPen);
        side.Controls.Add(Heading("Virtual print server"));
        side.Controls.Add(Pair(_serverOn, _network));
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
        Press(_start, _laser.PressStart);
        Press(_stop, _laser.PressStop);
        Press(_up, () => _laser.PressArrow(-1));
        Press(_down, () => _laser.PressArrow(1));
        Press(_delete, _laser.PressDelete);
        Press(_power, _laser.SwitchPower);
        Press(_finish, _laser.FinishNow);
        Press(_newMaterial, _laser.Material.Clear);
        _open.Click += (_, _) => ChooseJobs();
        _byPen.CheckedChanged += (_, _) => _bed.ShowPens(_byPen.Checked);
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
        string screen = string.Join("\n", PanelDisplay.Read(_laser));
        if (_screen.Text != screen) _screen.Text = screen;
        string air = _laser.Current is { Row: not null } step
            ? $"Air: the job asks for it {(step.AirAsked ? "on" : "off")}"
            : "Air: -";
        if (_air.Text != air) _air.Text = air;

        bool ready = _laser.State == LaserState.Ready, running = _laser.State == LaserState.Running;
        _start.Enabled = ready && _laser.Selected >= 0;
        _stop.Enabled = running;
        _start.BackColor = _start.Enabled ? StartColor : IdleKey;
        _stop.BackColor = running ? StopColor : IdleKey;
        _finish.Enabled = running;
        _up.Enabled = ready && _laser.Selected > 0;
        _down.Enabled = ready && _laser.Selected < _laser.Jobs.Count - 1;
        _delete.Enabled = ready && _laser.Selected >= 0;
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
