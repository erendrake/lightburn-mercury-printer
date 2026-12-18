using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.LightBurn;
using MercuryLaser.LightBurn.Api;
using MercuryLaser.Release;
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
/// On the right is a picture of the job on the laser's table (<see cref="JobPictureView"/>),
/// with LightBurn's own picture under it. Anything skipped or changed in the drawing shows
/// in an amber strip. Before sending, one question covers whatever needs a second thought
/// (<see cref="SendConcerns"/>), and every send is written to a log (<see cref="SendLog"/>).
///
/// A LightBurn file with more than one page shows a Page list in the bar. It starts on the
/// page LightBurn was showing when the file was saved, and only the chosen page is sent.
///
/// While following, it also checks that the machine set up in LightBurn matches the
/// laser. If it does not, a red strip says so and Send asks before going ahead. If more
/// than one LightBurn window is open, nothing can be sent until all but one are closed.
///
/// Colors follow Windows' light or dark setting (see <see cref="Theme"/>). The Settings
/// button opens <see cref="SettingsForm"/>, where the laser's network address is set.
///
/// The file is read again at the moment Send is clicked, so what goes to the laser is
/// always the version that was last saved in LightBurn.
/// </summary>
internal sealed class MainForm : Form
{
    /// <summary>The window's title, the name LightBurn shows when pairing, and the title of every question.</summary>
    internal const string ApplicationName = "Laser Send";

    /// <summary>How often to ask LightBurn what it has open while following.</summary>
    private const int FollowIntervalMs = 2000;

    /// <summary>Space between the window's edge and what is in it.</summary>
    private const int OuterMargin = 16;

    /// <summary>Space between the panels.</summary>
    private const int PanelGap = 12;

    // The picture takes a share of the window's width, so it grows when the window does,
    // between these two widths.
    private const int NarrowestPicture = 340;
    private const int WidestPicture = 580;
    private const int PictureShareOfWidthPercent = 30;
    private const int CardPadding = 10;
    private const int TableLabelRoom = 26;      // the same room JobPictureView leaves for its labels

    // ---- the bar across the top: plain Windows controls, so it matches the title bar ----
    private readonly Button _open = new()
    {
        Text = "Open LightBurn file...", AutoSize = true, Padding = new Padding(10, 3, 10, 3), Font = Theme.BoldFont,
    };
    private readonly Button _settings = new() { Text = "Settings...", AutoSize = true, Padding = new Padding(10, 3, 10, 3) };
    private readonly Button _experiments = new() { Text = "Experiments...", AutoSize = true, Padding = new Padding(10, 3, 10, 3) };
    private readonly CheckBox _follow = new() { Text = "Follow LightBurn", AutoSize = true, Margin = new Padding(16, 9, 0, 0) };
    private readonly Label _fileLabel = new()
    {
        Text = "No file open", AutoSize = true, Margin = new Padding(20, 11, 0, 0), Font = Theme.BoldFont, UseMnemonic = false,
    };
    private readonly Label _pageLabel = new() { Text = "Page:", AutoSize = true, Margin = new Padding(20, 11, 0, 0), Visible = false };
    private readonly ComboBox _page = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Margin = new Padding(6, 7, 0, 0), Visible = false,
    };
    private readonly Panel _barEdge = new() { Dock = DockStyle.Top, Height = 1 };

    // ---- messages. Each hides itself when it has nothing to say, except the status line. ----

    /// <summary>The machine in LightBurn does not match the laser. Tall enough for two lines.</summary>
    private readonly MessageStrip _setupNote = new(DockStyle.Top, MessageStrip.TwoLines, hideWhenEmpty: true);

    /// <summary>Something in the drawing was skipped, changed or cannot be trusted.</summary>
    private readonly MessageStrip _warningNote = new(DockStyle.Top, MessageStrip.TwoLines, hideWhenEmpty: true);

    /// <summary>What LightBurn is doing.</summary>
    private readonly MessageStrip _lightBurnNote = new(DockStyle.Top, MessageStrip.OneLine, hideWhenEmpty: true);

    /// <summary>Ready, sending, sent or not sent. Always there, just above the Send button.</summary>
    private readonly MessageStrip _status = new(DockStyle.Bottom, MessageStrip.OneLine, hideWhenEmpty: false);

    /// <summary>Says a newer Laser Send is ready. A strip of its own, so it never covers what happened to a job.</summary>
    private readonly MessageStrip _updateNote = new(DockStyle.Bottom, MessageStrip.OneLine, hideWhenEmpty: true);

    // ---- the body ----
    private readonly PenListView _pens = new() { Dock = DockStyle.Fill };
    private readonly TextBox _details = new()
    {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle,
        Dock = DockStyle.Fill,
        Text = "Open a LightBurn file, drag one onto this window, or tick Follow LightBurn.",
    };
    /// <summary>The job on the laser's table: what will actually be worked, and where.</summary>
    private readonly JobPictureView _jobPicture = new() { Dock = DockStyle.Top, Height = 280 };

    /// <summary>LightBurn's own small picture of the drawing, under the picture of the job.</summary>
    private readonly PictureBox _thumbnail = new() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly Label _thumbnailCaption = new()
    {
        Text = "As saved in LightBurn", Dock = DockStyle.Bottom, Height = 30,
        TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.PaperCaption,
    };

    /// <summary>Holds the picture and its gap to the list. Hidden when the file has no picture.</summary>
    private readonly Panel _preview = new() { Dock = DockStyle.Right, Width = NarrowestPicture + PanelGap, Padding = new Padding(PanelGap, 0, 0, 0), Visible = false };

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
    private bool _jobReady;                 // a file is loaded and converted without trouble
    private bool _sending;                  // a job is on its way to the laser
    private string? _blockReason;           // why nothing may be sent right now, if so
    private string? _notReadyStatus;        // what is missing from the settings before anything can be sent
    private string? _setupProblem;          // what is wrong with LightBurn's machine, if anything is
    private bool _unsavedChanges;           // LightBurn has changes to the drawing that are not in the file
    private bool _fillingPageList;          // we are filling the page list ourselves, not the person choosing
    private int? _chosenPage;               // the page the person chose, counting from 0; null means LightBurn's page
    private int _chosenWhileSavedOn;        // the page LightBurn was showing at the save, when the choice was made
    private readonly SendLog _sendLog = new(SendLog.DefaultFolder);
    private readonly ActivityLog _activity = new(ActivityLog.DefaultPath);
    private readonly UpdateCheck _updates;
    private readonly JobSendRunner _sender;

    public MainForm(string? initialFile)
    {
        _sender = new JobSendRunner(_sendLog, _activity, this);
        _follower = new LightBurnFollower(_lightBurnApi, LightBurnWindows.Count);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        _updates = new UpdateCheck(_activity);
        Text = $"{ApplicationName} {AppVersion.Of(typeof(MainForm).Assembly)}";
        Icon = LoadIcon() ?? Icon;
        Font = Theme.BodyFont;
        ClientSize = new Size(1200, 800);
        MinimumSize = new Size(940, 640);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;

        // The window and the bar keep Windows' own background color, so the bar matches the
        // title bar in light and in dark. A thin line separates the bar from the rest.
        FlowLayoutPanel bar = new() { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(OuterMargin - 4, 10, OuterMargin, 10) };
        bar.Controls.Add(_open);
        bar.Controls.Add(_settings);
        bar.Controls.Add(_experiments);
        bar.Controls.Add(_follow);
        bar.Controls.Add(_fileLabel);
        bar.Controls.Add(_pageLabel);
        bar.Controls.Add(_page);

        // The pictures sit on a white card with an edge, like a sheet of paper. From the top:
        // a heading, the job on the laser's table, then LightBurn's own picture and its caption.
        Label tableCaption = new()
        {
            Text = "What the laser will do", Dock = DockStyle.Top, Height = 32, Font = Theme.BoldFont,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.PaperCaption,
        };
        Panel card = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(CardPadding), BackColor = Theme.PaperBack };
        card.Controls.Add(_thumbnail);
        card.Controls.Add(_thumbnailCaption);
        card.Controls.Add(_jobPicture);
        card.Controls.Add(tableCaption);
        _preview.Controls.Add(card);

        Panel detailsHolder = new() { Dock = DockStyle.Bottom, Height = 176 + PanelGap, Padding = new Padding(0, PanelGap, 0, 0) };
        detailsHolder.Controls.Add(_details);

        _send.FlatAppearance.BorderSize = 1;
        Panel sendHolder = new() { Dock = DockStyle.Bottom, Height = 70 + PanelGap, Padding = new Padding(0, PanelGap, 0, 0) };
        sendHolder.Controls.Add(_send);

        // Everything under the bar sits inside a margin, so nothing touches the window's edge.
        // Docked controls claim their edges in reverse order of adding: the Send button
        // along the bottom, the status line and the update note above it, the three message strips at the top
        // (the machine warning first, then LightBurn, then things to check in the drawing),
        // the pictures on the right, the details under the list. The pen list fills what is left.
        Panel body = new() { Dock = DockStyle.Fill, Padding = new Padding(OuterMargin, PanelGap, OuterMargin, OuterMargin) };
        body.Controls.Add(_pens);
        body.Controls.Add(detailsHolder);
        body.Controls.Add(_preview);
        body.Controls.Add(_warningNote);
        body.Controls.Add(_lightBurnNote);
        body.Controls.Add(_setupNote);
        body.Controls.Add(_updateNote);
        body.Controls.Add(_status);
        body.Controls.Add(sendHolder);

        Controls.Add(body);
        Controls.Add(_barEdge);
        Controls.Add(bar);
        ResumeLayout(performLayout: true);

        ShowStatus("", MessageKind.Neutral);
        ApplyColors();

        _open.Click += (_, _) => ChooseFile();
        _settings.Click += (_, _) => OpenSettings();
        _experiments.Click += (_, _) => OpenExperiments();
        _send.Click += async (_, _) => await SendAsync();
        _follow.CheckedChanged += async (_, _) => await FollowBoxChangedAsync();
        _page.SelectedIndexChanged += (_, _) => PageChosen();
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
            _activity.Write($"Laser Send started, version {AppVersion.Of(typeof(MainForm).Assembly)}.");
            _ = LookForUpdateAsync();   // on the side: opening a file must not wait for it
            if (initialFile is not null) OpenByHand(initialFile);
            else if (_state.FollowLightBurn && _state.LightBurnSecret is not null) await StartFollowingAsync();
        };
        FormClosing += (_, e) =>
        {
            if (!_sending) return;
            e.Cancel = true;            // closing would cut the job off, and the laser could get half of it
            ShowStatus("Wait until the job has gone to the laser, then close this window.", MessageKind.Warning);
        };
        FormClosed += (_, e) =>
        {
            _followTimer.Dispose();
            _lightBurnApi.Dispose();
            _thumbnail.Image?.Dispose();
            // Not when Windows is shutting down: it could stop the updater halfway. Next time, then.
            if (e.CloseReason != CloseReason.WindowsShutDown) _updates.ApplyAfterExit();
        };
    }

    /// <summary>Gets a newer Laser Send if there is one, and says so. It is installed when the window closes.</summary>
    private async Task<UpdateResult> LookForUpdateAsync()
    {
        UpdateResult result = await _updates.DownloadNewerAsync();
        if (result.State == UpdateState.Ready && !IsDisposed)
        {
            _updateNote.ShowMessage($"A newer Laser Send ({result.Version}) is ready. " +
                                    "It will be installed when you close this window.", MessageKind.Good);
        }
        return result;
    }

    /// <summary>Lets the picture grow with the window: a share of the width, within limits.</summary>
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int share = ClientSize.Width * PictureShareOfWidthPercent / 100;
        int width = Math.Clamp(share, LogicalToDeviceUnits(NarrowestPicture), LogicalToDeviceUnits(WidestPicture));
        _preview.Width = width + LogicalToDeviceUnits(PanelGap);

        // The table picture is as wide as the card allows and exactly as tall as the table needs.
        int insideCard = width - 2 * LogicalToDeviceUnits(CardPadding) - 2;
        _jobPicture.Height = JobPictureView.HeightFor(insideCard, LogicalToDeviceUnits(TableLabelRoom));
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
        if (!string.Equals(path, _path, StringComparison.OrdinalIgnoreCase)) _chosenPage = null;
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
            _state.ApplyTo(settings);           // where the laser is and the bed size, if set on the Settings page
            LaserJob job = ConvertChosenPage(settings, _path);
            _notReadyStatus = SendReadiness.NotReadyStatus(settings);
            ShowJob(job);
            return (settings, job);
        }
        catch (Exception e)
        {
            ShowProblem(e.Message);
            return null;
        }
    }

    /// <summary>
    /// Converts the page the person chose, or the page LightBurn was showing at the save if they
    /// chose none. A choice is dropped when it no longer fits the file: that page is gone, or the
    /// file was saved again from another page in LightBurn, which then is the page meant.
    /// </summary>
    private LaserJob ConvertChosenPage(LaserSettings settings, string path)
    {
        if (_chosenPage is int page)
        {
            try
            {
                LaserJob chosen = DrawingConverter.ConvertFile(settings, path, SavedUnits(), page);
                if (chosen.Pages?.Saved == _chosenWhileSavedOn) return chosen;
            }
            catch (PageNotFoundException)
            {
                // that page was deleted in LightBurn: go back to LightBurn's page, below
            }
            _chosenPage = null;
        }
        return DrawingConverter.ConvertFile(settings, path, SavedUnits());
    }

    /// <summary>The person picked a page from the list: show that page's job.</summary>
    private void PageChosen()
    {
        if (_fillingPageList || _page.SelectedIndex < 0) return;
        if (_page.Tag is not DrawingPages pages || _page.SelectedIndex == pages.Sent) return;
        _chosenPage = _page.SelectedIndex;
        _chosenWhileSavedOn = pages.Saved;
        Prepare();
    }

    /// <summary>Fills the page list for a file with several pages, or hides it.</summary>
    private void ShowPages(DrawingPages? pages)
    {
        _fillingPageList = true;
        _page.Tag = pages;
        _page.BeginUpdate();
        _page.Items.Clear();
        if (pages is not null)
        {
            foreach (string name in pages.Names) _page.Items.Add(name);
            _page.SelectedIndex = pages.Sent;
        }
        _page.EndUpdate();
        _pageLabel.Visible = _page.Visible = pages is not null;
        _fillingPageList = false;
    }

    /// <summary>The units LightBurn last said it uses, or null if it never said.</summary>
    private DisplayUnits? SavedUnits() =>
        DisplayUnits.FromApiNames(_state.LightBurnSpeedUnit, _state.LightBurnDistanceUnit);

    private void ShowJob(LaserJob job)
    {
        _pens.ShowPens(job.Pens, job.Units.Speed);

        // Things to check come first and are marked, then the plain notes.
        IEnumerable<string> checks = job.Warnings.Select(warning => "Check: " + warning);
        IEnumerable<string> notes = job.Notes.Except(job.Warnings).Select(note => "Note: " + note);
        // The origin corner goes right under the placement: both say where the work will land.
        List<string> lines = [job.Placement];
        if (job.Origin.Length > 0) lines.Add(job.Origin);
        _details.Text = string.Join(Environment.NewLine, [.. lines, "", .. checks, .. notes]);
        _showingProblem = false;
        ColorDetails();

        _warningNote.ShowMessage(job.Warnings.Count switch
        {
            0 => "",
            1 => job.Warnings[0],
            _ => $"{job.Warnings.Count} things to check before sending. They are listed below, each marked \"Check\".",
        }, MessageKind.Warning);

        _jobPicture.ShowPicture(job.Picture);
        ShowThumbnail(job.Thumbnail);
        ShowPages(job.Pages);
        _preview.Visible = true;
        _jobReady = true;
        UpdateSendButton();
        if (_blockReason is not null) ShowStatus(BlockedStatus, MessageKind.Error);
        else if (_notReadyStatus is not null) ShowStatus(_notReadyStatus, MessageKind.Warning);
        else ShowStatus("Ready. Check the list, then click Send to laser.", MessageKind.Ready);
    }

    private void ShowProblem(string message)
    {
        _pens.ShowPens([], (SavedUnits() ?? DisplayUnits.Default).Speed);
        _details.Text = "This file can't be sent:" + Environment.NewLine + Environment.NewLine + message;
        _showingProblem = true;
        ColorDetails();
        _warningNote.ShowMessage("", MessageKind.Warning);
        _jobPicture.ShowPicture(null);
        ShowThumbnail(null);
        if (_chosenPage is null) ShowPages(null);       // after a chosen page fails, the list stays, to choose another
        _preview.Visible = false;
        _jobReady = false;
        UpdateSendButton();
        ShowStatus("", MessageKind.Neutral);
    }

    /// <summary>Shows the picture LightBurn saved in the file, or hides the picture area if there is none.</summary>
    private void ShowThumbnail(byte[]? png)
    {
        Image? previous = _thumbnail.Image;
        _thumbnail.Image = png is null ? null : LoadPicture(png);
        previous?.Dispose();
        _thumbnailCaption.Visible = _thumbnail.Image is not null;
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
        // Look again right now: a second LightBurn window may have been opened since the last look.
        if (_follow.Checked && LightBurnWindows.Count() is int windows and > 1)
        {
            BlockSending(LightBurnFollower.SeveralWindowsMessage(windows));
            ShowLightBurnNote(_blockReason!, MessageKind.Error);
        }
        if (_blockReason is not null) return;

        (LaserSettings Settings, LaserJob Job)? prepared = Prepare();     // re-read, so we send what was last saved
        if (prepared is null || _path is not string path) return;
        (LaserSettings settings, LaserJob job) = prepared.Value;

        // One question for everything worth a second thought, with No as the answer if Enter is hit.
        IReadOnlyList<string> concerns = SendConcerns.For(
            _setupProblem, _follow.Checked && _unsavedChanges, Path.GetFileName(path),
            _sendLog.SentJustNow(job.Bytes, SendConcerns.JustSentWindow));
        if (concerns.Count > 0 && !Confirm(SendConcerns.Question(concerns))) return;

        _sending = true;
        UpdateSendButton();
        _open.Enabled = false;
        _settings.Enabled = false;
        _experiments.Enabled = false;
        _page.Enabled = false;
        // The diary names the page sent from a file with more than one (D59).
        string page = job.Pages is DrawingPages pages ? $" ({pages.Describe()})" : "";

        try
        {
            await _sender.SendAsync(settings, job, Path.GetFileName(path) + page, ShowStatus, logFile: path);
        }
        finally
        {
            _sending = false;
            UpdateSendButton();
            _open.Enabled = true;
            _settings.Enabled = true;
            _experiments.Enabled = true;
            _page.Enabled = true;
        }
    }

    // ---- settings ----

    /// <summary>Shows the Settings page: where the laser is on the network, and the bed size.</summary>
    private void OpenSettings()
    {
        if (SettingsOrNull() is not LaserSettings fromFile)
        {
            ShowStatus($"The settings file ({LaserSettings.FileName}) can't be read, so Settings can't be opened.", MessageKind.Error);
            return;
        }
        using SettingsForm page = new(_state, fromFile, LookForUpdateAsync);
        if (page.ShowDialog(this) != DialogResult.OK) return;

        if (_path is null) ShowStatus("Settings saved.", MessageKind.Good);
        else Prepare();                         // read again with the new settings: Ready, or what is still missing
    }

    /// <summary>Shows the Experiments window: step-by-step test jobs, each with its own Send button.</summary>
    private void OpenExperiments()
    {
        using ExperimentsForm experiments = new(_state, _sendLog, _activity) { Icon = Icon };
        experiments.ShowDialog(this);
    }

    /// <summary>Asks a yes-or-no question about sending. No is the default, so sending is always on purpose.</summary>
    private bool Confirm(string question) => SendQuestion.Ask(this, question);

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
        BlockSending(null);                     // a file opened by hand is that file, whatever LightBurn has open
        _unsavedChanges = false;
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
            LaserSettings? inUse = SettingsInUseOrNull();
            update = await Task.Run(() => _follower.Check(secret, folders, inUse));
        }
        finally
        {
            _askingLightBurn = false;
        }
        if (!_follow.Checked) return;           // unticked while we were asking

        // LightBurn's units changed: show the same file again in the new units.
        bool unitsChanged = update.Units is DisplayUnits units && units != SavedUnits();
        if (unitsChanged)
        {
            _state.LightBurnSpeedUnit = update.Units!.Speed.Label;
            _state.LightBurnDistanceUnit = update.Units.Distance.Label;
            _state.Save();
        }

        switch (update.State)
        {
            case FollowState.FileFound when update.FilePath is string path:
                bool differentFile = !string.Equals(path, _path, StringComparison.OrdinalIgnoreCase);
                bool savedAgain = !differentFile && File.GetLastWriteTimeUtc(path) != _loadedFileTime;
                if (differentFile || savedAgain) Open(path);
                else if (unitsChanged) Prepare();
                break;

            case FollowState.NotAuthorized:
                // LightBurn forgot us (or a different copy of it answered). Ask again next time.
                _state.LightBurnSecret = null;
                _state.Save();
                StopFollowing(remember: false);
                break;
        }
        _unsavedChanges = update.State == FollowState.FileFound && update.HasUnsavedChanges;
        bool severalWindows = update.State == FollowState.SeveralWindows;
        bool allIsWell = update.State == FollowState.FileFound && !update.HasUnsavedChanges;
        ShowLightBurnNote(update.Message, severalWindows ? MessageKind.Error : allIsWell ? MessageKind.Good : MessageKind.Warning);
        BlockSending(severalWindows ? update.Message : null);

        // Only a real answer from LightBurn changes the verdict on its machine. If LightBurn
        // has been closed since, the last verdict stands: the file was still drawn on that machine.
        bool lightBurnAnswered = update.State is FollowState.FileFound or FollowState.NothingSaved or FollowState.FileNotFound;
        if (lightBurnAnswered) ShowSetupProblem(update.SetupProblem);
    }

    /// <summary>
    /// The settings in use, with what was saved on the Settings page on top (the bed size, for
    /// checking LightBurn's machine), or null if the settings file can't be read right now.
    /// </summary>
    private LaserSettings? SettingsInUseOrNull()
    {
        LaserSettings? settings = SettingsOrNull();
        if (settings is not null) _state.ApplyTo(settings);
        return settings;
    }

    /// <summary>The settings file alone, or null if it can't be read right now.</summary>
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

    private const string BlockedStatus = "Nothing can be sent until only one LightBurn window is open.";

    /// <summary>
    /// Stops sending, or allows it again when <paramref name="reason"/> is null. Used while
    /// more than one LightBurn window is open, when it is not clear which drawing is meant.
    /// </summary>
    private void BlockSending(string? reason)
    {
        if (reason == _blockReason) return;
        bool wasBlocked = _blockReason is not null;
        _blockReason = reason;
        UpdateSendButton();

        if (reason is not null) ShowStatus(BlockedStatus, MessageKind.Error);
        else if (wasBlocked && _path is not null) Prepare();           // read the file again and say "Ready"
        else if (wasBlocked) ShowStatus("", MessageKind.Neutral);
    }

    /// <summary>
    /// The Send button works only with a good file loaded, settings that can reach the laser,
    /// nothing blocking, and no job on its way.
    /// </summary>
    private void UpdateSendButton()
    {
        bool enabled = _jobReady && !_sending && _blockReason is null && _notReadyStatus is null;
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
        _warningNote.Recolor();
        _lightBurnNote.Recolor();
        _status.Recolor();
        _updateNote.Recolor();
        UpdateSendButton();
    }

    /// <summary>Windows switched between light and dark (or changed its colors) while the window was open.</summary>
    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        ApplyColors();
    }
}
