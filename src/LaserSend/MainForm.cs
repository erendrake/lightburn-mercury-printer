using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.LightBurn.Api;
using MercuryLaser.Sending;
using Timer = System.Windows.Forms.Timer;

namespace LaserSend;

/// <summary>
/// Laser Send: see what a LightBurn project will cut and engrave, then click Send.
///
/// A file gets here three ways: the Open button, dropping it on the window, or
/// "Follow LightBurn", which keeps loading whatever LightBurn has open and reloads it
/// each time it is saved there.
///
/// The window shows the list of pens (with LightBurn's layer colors), the picture
/// LightBurn saved in the file, and the details: where the drawing sits on the table and
/// anything that was skipped. The Send button is the wide green one along the bottom.
///
/// While following, it also checks that the machine set up in LightBurn matches the
/// laser. If it does not, a red strip says so and Send asks before going ahead.
///
/// Colors follow Windows' light or dark setting (see <see cref="Theme"/>). The Settings
/// button opens <see cref="SettingsForm"/>, where the laser's network address is set.
///
/// The file is read again at the moment Send is clicked, so what goes to the laser is
/// always the version that was last saved in LightBurn.
/// </summary>
internal sealed class MainForm : Form
{
    private const string ApplicationName = "Laser Send";

    /// <summary>How often to ask LightBurn what it has open while following.</summary>
    private const int FollowIntervalMs = 2000;

    /// <summary>Space between the window's edge and what is in it.</summary>
    private const int OuterMargin = 16;

    /// <summary>Space between the panels.</summary>
    private const int PanelGap = 12;

    // ---- the bar across the top: plain Windows controls, so it matches the title bar ----
    private readonly Button _open = new()
    {
        Text = "Open LightBurn file...", AutoSize = true, Padding = new Padding(10, 3, 10, 3), Font = Theme.BoldFont,
    };
    private readonly Button _settings = new() { Text = "Settings...", AutoSize = true, Padding = new Padding(10, 3, 10, 3) };
    private readonly CheckBox _follow = new() { Text = "Follow LightBurn", AutoSize = true, Margin = new Padding(14, 9, 0, 0) };
    private readonly Label _fileLabel = new()
    {
        Text = "No file open", AutoSize = true, Margin = new Padding(18, 10, 0, 0), Font = Theme.BoldFont, UseMnemonic = false,
    };
    private readonly Panel _barEdge = new() { Dock = DockStyle.Top, Height = 1 };

    // ---- messages. Each hides itself when it has nothing to say, except the status line. ----

    /// <summary>The machine in LightBurn does not match the laser. Tall enough for two lines.</summary>
    private readonly MessageStrip _setupNote = new(DockStyle.Top, height: 52, hideWhenEmpty: true);

    /// <summary>What LightBurn is doing.</summary>
    private readonly MessageStrip _lightBurnNote = new(DockStyle.Top, height: 32, hideWhenEmpty: true);

    /// <summary>Ready, sending, sent or not sent. Always there, just above the Send button.</summary>
    private readonly MessageStrip _status = new(DockStyle.Bottom, height: 32, hideWhenEmpty: false);

    // ---- the body ----
    private readonly PenListView _pens = new() { Dock = DockStyle.Fill };
    private readonly TextBox _details = new()
    {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle,
        Dock = DockStyle.Fill,
        Text = "Open a LightBurn file, drag one onto this window, or tick Follow LightBurn.",
    };
    private readonly PictureBox _thumbnail = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };

    /// <summary>Holds the picture and its gap to the list. Hidden when the file has no picture.</summary>
    private readonly Panel _preview = new() { Dock = DockStyle.Right, Width = 320 + PanelGap, Padding = new Padding(PanelGap, 0, 0, 0), Visible = false };

    /// <summary>The big green button along the bottom: the one control that reaches the laser.</summary>
    private readonly Button _send = new() { Text = "Send to laser", Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, Font = Theme.SendFont };
    private readonly Timer _followTimer = new() { Interval = FollowIntervalMs };

    private readonly LocalState _state = LocalState.Load();
    private readonly LightBurnApiClient _lightBurnApi = new();
    private readonly LightBurnFollower _follower;

    private string? _path;
    private DateTime _loadedFileTime;       // the file's last-saved time when we last read it
    private bool _askingLightBurn;          // a question to LightBurn is in flight
    private bool _settingFollowBox;         // we are ticking the box ourselves, not the person
    private bool _showingProblem;           // the details box holds an error, not a job
    private string? _setupProblem;          // what is wrong with LightBurn's machine, if anything is

    public MainForm(string? initialFile)
    {
        _follower = new LightBurnFollower(_lightBurnApi);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = ApplicationName;
        Icon = LoadIcon() ?? Icon;
        Font = Theme.BodyFont;
        ClientSize = new Size(1080, 720);
        MinimumSize = new Size(820, 560);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;

        // The window and the bar keep Windows' own background color, so the bar matches the
        // title bar in light and in dark. A thin line separates the bar from the rest.
        FlowLayoutPanel bar = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(OuterMargin - 4, 10, OuterMargin, 10) };
        bar.Controls.Add(_open);
        bar.Controls.Add(_settings);
        bar.Controls.Add(_follow);
        bar.Controls.Add(_fileLabel);

        // The picture sits on a white card with an edge, like a sheet of paper.
        Label previewCaption = new()
        {
            Text = "As saved in LightBurn", Dock = DockStyle.Bottom, Height = 24,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.PaperCaption,
        };
        Panel card = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(10), BackColor = Theme.PaperBack };
        card.Controls.Add(_thumbnail);
        card.Controls.Add(previewCaption);
        _preview.Controls.Add(card);

        Panel detailsHolder = new() { Dock = DockStyle.Bottom, Height = 150 + PanelGap, Padding = new Padding(0, PanelGap, 0, 0) };
        detailsHolder.Controls.Add(_details);

        _send.FlatAppearance.BorderSize = 1;
        Panel sendHolder = new() { Dock = DockStyle.Bottom, Height = 64 + PanelGap, Padding = new Padding(0, PanelGap, 0, 0) };
        sendHolder.Controls.Add(_send);

        // Everything under the bar sits inside a margin, so nothing touches the window's edge.
        // Docked controls claim their edges in reverse order of adding: the Send button
        // along the bottom, the status line above it, the two message strips at the top
        // (the machine warning first), the picture on the right, the details under the
        // list. The pen list fills what is left.
        Panel body = new() { Dock = DockStyle.Fill, Padding = new Padding(OuterMargin, PanelGap, OuterMargin, OuterMargin) };
        body.Controls.Add(_pens);
        body.Controls.Add(detailsHolder);
        body.Controls.Add(_preview);
        body.Controls.Add(_lightBurnNote);
        body.Controls.Add(_setupNote);
        body.Controls.Add(_status);
        body.Controls.Add(sendHolder);

        Controls.Add(body);
        Controls.Add(_barEdge);
        Controls.Add(bar);
        ResumeLayout(performLayout: true);

        SetSendEnabled(false);
        ShowStatus("", MessageKind.Neutral);
        ApplyColors();

        _open.Click += (_, _) => ChooseFile();
        _settings.Click += (_, _) => OpenSettings();
        _send.Click += async (_, _) => await SendAsync();
        _follow.CheckedChanged += async (_, _) => await FollowBoxChangedAsync();
        _followTimer.Tick += async (_, _) => await AskLightBurnAsync();
        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        };
        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files) OpenByHand(files[0]);
        };
        Shown += async (_, _) =>
        {
            if (initialFile is not null) OpenByHand(initialFile);
            else if (_state.FollowLightBurn && _state.LightBurnSecret is not null) await StartFollowingAsync();
        };
        FormClosed += (_, _) =>
        {
            _followTimer.Dispose();
            _lightBurnApi.Dispose();
            _thumbnail.Image?.Dispose();
        };
    }

    /// <summary>The icon for the title bar, carried inside the program. Null if it is missing.</summary>
    private static Icon? LoadIcon()
    {
        using Stream? stream = typeof(MainForm).Assembly.GetManifestResourceStream("LaserSend.ico");
        return stream is null ? null : new Icon(stream);
    }

    // ---- opening a file ----

    private void ChooseFile()
    {
        using OpenFileDialog dialog = new()
        {
            Filter = "LightBurn projects (*.lbrn2)|*.lbrn2|XPS printouts (*.oxps;*.xps)|*.oxps;*.xps|All files (*.*)|*.*",
            InitialDirectory = _state.LastFolder ?? "",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) OpenByHand(dialog.FileName);
    }

    /// <summary>The person picked a file themselves, so stop following LightBurn.</summary>
    private void OpenByHand(string path)
    {
        StopFollowing(remember: true);
        Open(path);
    }

    private void Open(string path)
    {
        _path = path;
        _fileLabel.Text = Path.GetFileName(path);
        _state.LastFolder = Path.GetDirectoryName(Path.GetFullPath(path));
        _state.Save();
        Prepare();
    }

    /// <summary>
    /// Reads the file and shows what it will do. Returns the settings and the job,
    /// or null if the file can't be used.
    /// </summary>
    private (LaserSettings Settings, LaserJob Job)? Prepare()
    {
        if (_path is null) return null;
        try
        {
            _loadedFileTime = File.GetLastWriteTimeUtc(_path);
            LaserSettings settings = LaserSettings.Load(null);
            _state.ApplyTo(settings);           // where the laser is, if set on the Settings page
            LaserJob job = DrawingConverter.ConvertFile(settings, _path);
            ShowJob(job);
            return (settings, job);
        }
        catch (Exception e)
        {
            ShowProblem(e.Message);
            return null;
        }
    }

    private void ShowJob(LaserJob job)
    {
        _pens.ShowPens(job.Pens);
        IEnumerable<string> lines = job.Notes.Select(note => "Note: " + note).Prepend("").Prepend(job.Placement);
        _details.Text = string.Join(Environment.NewLine, lines);
        _showingProblem = false;
        ColorDetails();
        ShowThumbnail(job.Thumbnail);
        SetSendEnabled(true);
        ShowStatus("Ready. Check the list, then click Send to laser.", MessageKind.Ready);
    }

    private void ShowProblem(string message)
    {
        _pens.ShowPens([]);
        _details.Text = "This file can't be sent:" + Environment.NewLine + Environment.NewLine + message;
        _showingProblem = true;
        ColorDetails();
        ShowThumbnail(null);
        SetSendEnabled(false);
        ShowStatus("", MessageKind.Neutral);
    }

    /// <summary>Shows the picture LightBurn saved in the file, or hides the picture area if there is none.</summary>
    private void ShowThumbnail(byte[]? png)
    {
        Image? previous = _thumbnail.Image;
        _thumbnail.Image = png is null ? null : LoadPicture(png);
        previous?.Dispose();
        _preview.Visible = _thumbnail.Image is not null;
    }

    private static Image? LoadPicture(byte[] png)
    {
        try
        {
            // Copy it, so the picture does not depend on the stream staying open.
            using MemoryStream stream = new(png);
            using Image loaded = Image.FromStream(stream);
            return new Bitmap(loaded);
        }
        catch (ArgumentException)
        {
            return null;                    // not a picture we can show; the job itself is unaffected
        }
    }

    // ---- sending ----

    private async Task SendAsync()
    {
        if (_setupProblem is not null && !ConfirmSendWithWrongMachine(_setupProblem)) return;

        (LaserSettings Settings, LaserJob Job)? prepared = Prepare();     // re-read, so we send what was last saved
        if (prepared is null) return;
        (LaserSettings settings, LaserJob job) = prepared.Value;

        SetSendEnabled(false);
        _open.Enabled = false;
        _settings.Enabled = false;
        ShowStatus("Sending...", MessageKind.Neutral);
        try
        {
            await Task.Run(() => JobSender.Send(settings, job.Bytes));
            ShowStatus($"Sent at {DateTime.Now:t}. Press Start on the laser.", MessageKind.Good);
        }
        catch (Exception e)
        {
            ShowStatus("Not sent: " + (e.InnerException?.Message ?? e.Message), MessageKind.Error);
        }
        finally
        {
            SetSendEnabled(true);
            _open.Enabled = true;
            _settings.Enabled = true;
        }
    }

    // ---- settings ----

    /// <summary>Shows the Settings page: where the laser is on the network.</summary>
    private void OpenSettings()
    {
        if (SettingsOrNull() is not LaserSettings fromFile)
        {
            ShowStatus($"The settings file ({LaserSettings.FileName}) can't be read, so Settings can't be opened.", MessageKind.Error);
            return;
        }
        using SettingsForm page = new(_state, fromFile);
        if (page.ShowDialog(this) == DialogResult.OK) ShowStatus("Settings saved.", MessageKind.Good);
    }

    /// <summary>The machine in LightBurn does not match the laser. Sending is still possible, but only on purpose.</summary>
    private bool ConfirmSendWithWrongMachine(string problem)
    {
        string question = problem + Environment.NewLine + Environment.NewLine + "Send to the laser anyway?";
        DialogResult answer = MessageBox.Show(this, question, ApplicationName,
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        return answer == DialogResult.Yes;
    }

    // ---- following LightBurn ----

    private async Task FollowBoxChangedAsync()
    {
        if (_settingFollowBox) return;
        if (_follow.Checked) await StartFollowingAsync();
        else StopFollowing(remember: true);
    }

    private async Task StartFollowingAsync()
    {
        SetFollowBox(true);

        // The first time, LightBurn has to be asked for permission. It shows its own dialog.
        if (_state.LightBurnSecret is null)
        {
            ShowLightBurnNote("Asking LightBurn for permission. Switch to LightBurn and click Allow.", MessageKind.Warning);
            try
            {
                _askingLightBurn = true;
                _state.LightBurnSecret = await Task.Run(() => _lightBurnApi.Pair(ApplicationName));
            }
            catch (LightBurnApiException e)
            {
                StopFollowing(remember: false);
                ShowLightBurnNote(e.Message, MessageKind.Warning);
                return;
            }
            finally
            {
                _askingLightBurn = false;
            }
        }

        _state.FollowLightBurn = true;
        _state.Save();
        _followTimer.Start();
        await AskLightBurnAsync();
    }

    /// <param name="remember">Whether to keep "not following" as the choice for next time.</param>
    private void StopFollowing(bool remember)
    {
        _followTimer.Stop();
        SetFollowBox(false);
        ShowLightBurnNote("", MessageKind.Neutral);
        ShowSetupProblem(null);                 // not following, so LightBurn's machine is not known
        if (remember && _state.FollowLightBurn)
        {
            _state.FollowLightBurn = false;
            _state.Save();
        }
    }

    /// <summary>One look at LightBurn: load its file if that changed, and say what is going on.</summary>
    private async Task AskLightBurnAsync()
    {
        if (_askingLightBurn || !_follow.Checked || !_open.Enabled || _state.LightBurnSecret is not string secret) return;

        FollowUpdate update;
        _askingLightBurn = true;
        try
        {
            string?[] folders = [Path.GetDirectoryName(_path), _state.LastFolder, .. OpenFileLocator.UsualFolders()];
            update = await Task.Run(() => _follower.Check(secret, folders, SettingsOrNull()));
        }
        finally
        {
            _askingLightBurn = false;
        }
        if (!_follow.Checked) return;           // unticked while we were asking

        switch (update.State)
        {
            case FollowState.FileFound when update.FilePath is string path:
                bool differentFile = !string.Equals(path, _path, StringComparison.OrdinalIgnoreCase);
                bool savedAgain = !differentFile && File.GetLastWriteTimeUtc(path) != _loadedFileTime;
                if (differentFile || savedAgain) Open(path);
                break;

            case FollowState.NotAuthorized:
                // LightBurn forgot us (or a different copy of it answered). Ask again next time.
                _state.LightBurnSecret = null;
                _state.Save();
                StopFollowing(remember: false);
                break;
        }
        bool allIsWell = update.State == FollowState.FileFound && !update.HasUnsavedChanges;
        ShowLightBurnNote(update.Message, allIsWell ? MessageKind.Good : MessageKind.Warning);

        // Only a real answer from LightBurn changes the verdict on its machine. If LightBurn
        // has been closed since, the last verdict stands: the file was still drawn on that machine.
        bool lightBurnAnswered = update.State is FollowState.FileFound or FollowState.NothingSaved or FollowState.FileNotFound;
        if (lightBurnAnswered) ShowSetupProblem(update.SetupProblem);
    }

    /// <summary>The settings for checking LightBurn's machine, or null if the settings file can't be read right now.</summary>
    private static LaserSettings? SettingsOrNull()
    {
        try
        {
            return LaserSettings.Load(null);
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or InvalidOperationException or UnauthorizedAccessException)
        {
            return null;                    // opening a file will show what is wrong with the settings
        }
    }

    private void SetFollowBox(bool ticked)
    {
        _settingFollowBox = true;
        _follow.Checked = ticked;
        _settingFollowBox = false;
    }

    // ---- messages and colors ----

    private void ShowStatus(string text, MessageKind kind) => _status.ShowMessage(text, kind);

    private void ShowLightBurnNote(string text, MessageKind kind) => _lightBurnNote.ShowMessage(text, kind);

    private void ShowSetupProblem(string? problem)
    {
        _setupProblem = problem;
        _setupNote.ShowMessage(problem ?? "", MessageKind.Error);
    }

    private void SetSendEnabled(bool enabled)
    {
        _send.Enabled = enabled;
        _send.BackColor = enabled ? Theme.SendBack : Theme.SendDisabledBack;
        _send.ForeColor = enabled ? Theme.SendText : Theme.SendDisabledText;
        _send.FlatAppearance.BorderColor = enabled ? Theme.SendEdge : Theme.SendDisabledBack;
    }

    private void ColorDetails()
    {
        (_details.BackColor, _details.ForeColor) = _showingProblem
            ? Theme.ColorsFor(MessageKind.Error)
            : (Theme.PanelBack, Theme.PanelText);
    }

    /// <summary>
    /// Sets every color that is ours. The rest of the window uses Windows' own colors,
    /// which follow light and dark by themselves.
    /// </summary>
    private void ApplyColors()
    {
        _barEdge.BackColor = Theme.Edge;
        ColorDetails();
        _pens.Recolor();
        _setupNote.Recolor();
        _lightBurnNote.Recolor();
        _status.Recolor();
        SetSendEnabled(_send.Enabled);
    }

    /// <summary>Windows switched between light and dark (or changed its colors) while the window was open.</summary>
    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        ApplyColors();
    }
}
