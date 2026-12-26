using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Experiments.Catalog;
using MercuryLaser.Geometry;
using MercuryLaser.Sending;

namespace LaserSend;

/// <summary>
/// The Experiments window: pick an experiment, read one step at a time, send that step's
/// job, and move on. Chris is usually on the phone while it is used, so the step number is
/// big enough to read out, and everything for Chris is on one small line at the end.
///
/// The words are the experiment's own (<see cref="ExperimentCatalog"/>); <see cref="StepSheet"/>
/// decides the headings. On the right is the step's job on the table, the same picture as in
/// the main window. Chris's changes come from experiments.json (<see cref="ExperimentOverrides"/>);
/// anything wrong with that file shows in an amber strip at the top.
///
/// Before sending, the job is checked against the limits in experiments.json and refused if
/// it goes past them. Sending the very same job twice in a row asks first, as the main
/// window does, also after the window was closed and opened again. Every send goes through
/// <see cref="JobSendRunner"/> into the same logs.
///
/// The shapes can be dragged about on the table picture, to where the material is. All the steps
/// of an experiment move together, and picking another experiment starts at the front left again.
///
/// The stamp test (experiment 25) shows its own boxes under the step's title
/// (<see cref="StampFields"/>). Changing one turns Send off at once and builds the step's job,
/// picture and status again (not the text, so it stays scrolled where it was);
/// <see cref="FieldEditGate"/> keeps a job built for the old values from being sent.
/// </summary>
internal sealed class ExperimentsForm : Form
{
    private const int OuterMargin = 16;
    private const int PanelGap = 12;
    private const int CardPadding = 10;
    private const int NarrowestPicture = 340;
    private const int WidestPicture = 560;
    private const int PictureShareOfWidthPercent = 38;
    private const int StepButtonWidth = 170;
    private const string FontNotHere = "That font is not on this PC, so the standard one is used.";
    private const string GettingReady = "Getting the stamp ready...";

    // ---- the bar across the top ----
    private readonly ComboBox _picker = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, Width = 620,
        MaxDropDownItems = 20, Margin = new Padding(8, 3, 0, 0), Anchor = AnchorStyles.Left | AnchorStyles.Right,
    };
    private readonly Button _close = new()
    {
        Text = "Close experiments", AutoSize = true, Padding = new Padding(10, 3, 10, 3), Margin = new Padding(16, 0, 0, 0),
    };
    private readonly Panel _barEdge = new() { Dock = DockStyle.Top, Height = 1 };

    // ---- the step ----
    private readonly MessageStrip _overrideNote = new(DockStyle.Top, MessageStrip.ThreeLines, hideWhenEmpty: true);
    private readonly Label _heading = new() { Dock = DockStyle.Top, Height = 44, Font = Theme.SendFont, UseMnemonic = false };
    private readonly Label _stepTitle = new() { Dock = DockStyle.Top, Height = 34, Font = Theme.BoldFont, UseMnemonic = false };
    private readonly RichTextBox _sheet = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, DetectUrls = false,
        ScrollBars = RichTextBoxScrollBars.Vertical, TabStop = false,
    };
    private readonly StampFields _stampFields = new() { Visible = false };

    // ---- the picture ----
    private readonly JobPictureView _picture = new() { Dock = DockStyle.Top, Height = 280 };
    private readonly Label _moveHint = new() { Dock = DockStyle.Top, Height = 56, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.PaperCaption, UseMnemonic = false };
    private readonly Button _frontLeft = new() { Text = "Move back to the front left corner", Dock = DockStyle.Bottom, Height = 38 };
    private readonly Panel _pictureHolder = new() { Dock = DockStyle.Right, Width = NarrowestPicture + PanelGap, Padding = new Padding(PanelGap, 0, 0, 0) };

    // ---- along the bottom ----
    private readonly Button _back = new() { Text = "< Back", Dock = DockStyle.Fill, Font = Theme.BoldFont };
    private readonly Button _send = new() { Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, Font = Theme.SendFont };
    private readonly Button _next = new() { Text = "Next >", Dock = DockStyle.Fill, Font = Theme.BoldFont };
    private readonly MessageStrip _status = new(DockStyle.Bottom, MessageStrip.TwoLines, hideWhenEmpty: false);

    private readonly LocalState _state;
    private readonly ExperimentOverrides _overrides;
    private readonly IReadOnlyList<ExperimentMenuEntry> _entries;
    private readonly JobSendRunner _sender;
    private readonly SendLog _sendLog;
    private readonly LastSentJob _lastSent = new();
    private readonly FieldEditGate _fieldGate = new();

    private int _selected = -1;             // the picked line of the list
    private bool _picking;                  // we are moving the selection ourselves
    private Experiment? _experiment;
    private string? _materialSize;          // how big the material must be, from the job last built for this step
    private int _stepIndex;                 // from 0
    private LaserSettings? _settings;       // the settings the step's job was built with
    private ExperimentContext? _context;    // what the step's job was built from
    private LaserJob? _job;                 // the step's job, when it built and may be sent
    private bool _canSend;                  // a job is ready, within the limits, and the settings can reach the laser
    private bool _sending;
    private Point2 _moveMm = new(0, 0);     // how far dad dragged this experiment, for all of its steps
    private bool _placeInUse;               // this step was sent, and the next one burns on the same piece

    /// <param name="state">What was saved on the Settings page: where the laser is and the bed size.</param>
    /// <param name="sendLog">The send log the main window uses.</param>
    /// <param name="activity">The activity diary the main window uses.</param>
    public ExperimentsForm(LocalState state, SendLog sendLog, ActivityLog activity)
    {
        _state = state;
        _sendLog = sendLog;
        _sender = new JobSendRunner(sendLog, activity, this);
        _overrides = ExperimentOverrides.Load(null);
        _entries = ExperimentMenu.Entries(ExperimentCatalog.All);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Laser Send: Experiments";
        Font = Theme.BodyFont;
        ClientSize = new Size(1040, 700);       // smaller than the main window, which stays in view around it
        MinimumSize = new Size(940, 660);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;

        _picker.Items.AddRange(_entries.Select(entry => (object)entry.Text).ToArray());
        _picker.ItemHeight = Theme.BodyFont.Height + 10;
        Label pickerLabel = new() { Text = "Experiment:", AutoSize = true, Margin = new Padding(0, 7, 0, 0), Font = Theme.BoldFont };
        TableLayoutPanel bar = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, RowCount = 1, Padding = new Padding(OuterMargin, 10, OuterMargin, 10) };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.Controls.Add(pickerLabel, 0, 0);
        bar.Controls.Add(_picker, 1, 0);
        bar.Controls.Add(_close, 2, 0);
        CancelButton = _close;                  // Esc closes too; FormClosing still refuses during a send

        // The picture sits on a white card, as in the main window.
        Label tableCaption = new()
        {
            Text = "What the laser will do", Dock = DockStyle.Top, Height = 32, Font = Theme.BoldFont,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.PaperCaption,
        };
        Panel card = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(CardPadding), BackColor = Theme.PaperBack };
        card.Controls.Add(_moveHint);
        card.Controls.Add(_picture);
        card.Controls.Add(tableCaption);
        _pictureHolder.Controls.Add(card);
        _pictureHolder.Controls.Add(_frontLeft);

        // The step: the big heading, its title, then the text. Docked controls claim their
        // edges in reverse order of adding.
        Panel stepArea = new() { Dock = DockStyle.Fill };
        stepArea.Controls.Add(_sheet);
        stepArea.Controls.Add(_stampFields);
        stepArea.Controls.Add(_stepTitle);
        stepArea.Controls.Add(_heading);

        _send.FlatAppearance.BorderSize = 1;
        TableLayoutPanel buttons = new() { Dock = DockStyle.Bottom, Height = 70 + PanelGap, ColumnCount = 3, RowCount = 1, Padding = new Padding(0, PanelGap, 0, 0) };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StepButtonWidth));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, StepButtonWidth));
        buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        buttons.Controls.Add(_back, 0, 0);
        buttons.Controls.Add(_send, 1, 0);
        buttons.Controls.Add(_next, 2, 0);

        // From the bottom: the status line, the three buttons above it. The amber strip for
        // experiments.json at the top, the picture on the right, the step fills the rest.
        Panel body = new() { Dock = DockStyle.Fill, Padding = new Padding(OuterMargin, PanelGap, OuterMargin, OuterMargin) };
        body.Controls.Add(stepArea);
        body.Controls.Add(_pictureHolder);
        body.Controls.Add(_overrideNote);
        body.Controls.Add(buttons);
        body.Controls.Add(_status);

        Controls.Add(body);
        Controls.Add(_barEdge);
        Controls.Add(bar);

        // Tab order follows the reading order: the list, Close, then Back, Send, Next. Without this the
        // body (added first, for docking) would come first and Send could get the focus by itself.
        bar.TabIndex = 0;
        body.TabIndex = 1;
        ResumeLayout(performLayout: true);

        _overrideNote.ShowMessage(ProblemsText(_overrides.Problems), MessageKind.Warning);
        ApplyColors();

        _picker.DrawItem += DrawPickerItem;
        _picker.SelectedIndexChanged += (_, _) => PickerChanged();
        _back.Click += (_, _) => MoveTo(_stepIndex - 1);
        _next.Click += (_, _) => MoveTo(_stepIndex + 1);
        _frontLeft.Click += (_, _) => MoveTheShapes(new Point2(0, 0));
        _picture.Moved += (_, e) => ShapesDragged(e);
        _send.Click += async (_, _) => await SendAsync();
        _stampFields.Edited += (_, _) =>
        {
            _fieldGate.Edited();
            _canSend = false;                   // the job on hand is for the old values
            ShowStatus(GettingReady, MessageKind.Neutral);
            UpdateButtons();
        };
        _stampFields.Changed += (_, _) =>
        {
            if (_fieldGate.RebuildDue(_sending)) BuildStepJob();
        };
        Load += (_, _) =>
        {
            _picker.SelectedIndex = ExperimentMenu.Selectable(_entries, 0, -1);
            ActiveControl = _picker;            // never Send: a stray Enter or Space must not send
        };
        FormClosing += (_, e) =>
        {
            if (!_sending) return;
            e.Cancel = true;            // the send is still going: its result has to land somewhere
            ShowStatus("Wait until the job has gone to the laser, then close this window.", MessageKind.Warning);
        };
    }

    /// <summary>Lets the picture grow with the window, and keeps it exactly as tall as the table needs.</summary>
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int share = ClientSize.Width * PictureShareOfWidthPercent / 100;
        int width = Math.Clamp(share, LogicalToDeviceUnits(NarrowestPicture), LogicalToDeviceUnits(WidestPicture));
        _pictureHolder.Width = width + LogicalToDeviceUnits(PanelGap);
        int insideCard = width - 2 * LogicalToDeviceUnits(CardPadding) - 2;
        _picture.Height = _picture.HeightFor(insideCard);
    }

    // ---- picking an experiment and a step ----

    /// <summary>A heading cannot be picked: move on to the nearest experiment instead.</summary>
    private void PickerChanged()
    {
        if (_picking) return;
        int index = ExperimentMenu.Selectable(_entries, _picker.SelectedIndex, _selected);
        if (index != _picker.SelectedIndex)
        {
            _picking = true;
            _picker.SelectedIndex = index;
            _picking = false;
        }

        if (index == _selected || index < 0) return;
        _selected = index;
        _experiment = _entries[index].Experiment;
        _stepIndex = 0;
        _moveMm = new Point2(0, 0);
        _placeInUse = false;
        ShowStep();
    }

    private void MoveTo(int stepIndex)
    {
        if (_experiment is null || stepIndex < 0 || stepIndex >= _experiment.Steps.Count) return;
        _stepIndex = stepIndex;
        _placeInUse = false;
        ShowStep();
    }

    // ---- moving the shapes about on the table ----

    /// <summary>True when dad dragged this experiment away from the front left.</summary>
    private bool Moved => _moveMm != new Point2(0, 0);

    /// <summary>
    /// False while a step has to land on a piece that an earlier step has burned: moving then
    /// would put the rest in the wrong place. Going back to the first step allows it again.
    /// </summary>
    private bool MayMove => !_sending && !_placeInUse && _job is not null
        && _experiment is Experiment experiment && experiment.CanMove && !experiment.Steps[_stepIndex].SamePiece;

    /// <summary>Send is off while the shapes are dragged, because the job on hand is for the old place.</summary>
    private void ShapesDragged(PictureMovedEventArgs moved)
    {
        if (!MayMove) return;
        _canSend = false;
        if (!moved.LetGo)
        {
            ShowStatus("Let go where the material is.", MessageKind.Neutral);
            UpdateButtons();
            return;
        }

        // From where the shapes really are: at the table's edge that is less than what was asked for.
        Point2 now = Moved ? PlaceNow() : new Point2(0, 0);
        MoveTheShapes(new Point2(now.X + moved.ByMm.X, now.Y + moved.ByMm.Y));
    }

    private void MoveTheShapes(Point2 moveMm)
    {
        _moveMm = moveMm;
        BuildStepJob();
    }

    /// <summary>How far this step's shapes are from their usual place.</summary>
    private Point2 PlaceNow()
    {
        if (_job is not LaserJob job || _context is not ExperimentContext context || _experiment is not Experiment experiment) return _moveMm;
        return ExperimentLayout.MovedBy(experiment.Steps[_stepIndex], context, job);
    }

    /// <summary>The box to drag by, the button to undo it, and a line that says what is possible.</summary>
    private void ShowMoving()
    {
        _picture.LetMove(MayMove && _job is LaserJob job ? WorkBox.Of(job) : null);
        _frontLeft.Enabled = MayMove && Moved;
        _moveHint.Text = _experiment is not Experiment experiment ? ""
            : !experiment.CanMove ? "This experiment cannot be moved."
            : experiment.Steps[_stepIndex].SamePiece || _placeInUse ? "The shapes stay here, because more than one step burns on this piece."
            : "Drag the shapes to where the material is. All the steps move with them.";
    }

    /// <summary>Shows the current step and builds its job, so the picture and the Send button are ready.</summary>
    private void ShowStep()
    {
        if (_experiment is not Experiment experiment) return;
        ExperimentStep step = experiment.Steps[_stepIndex];
        _send.Text = step.Build is null ? "Nothing to send for this step" : $"Send step {_stepIndex + 1} to laser";
        _stampFields.Visible = experiment.Number == StampExperiment.Number;
        _heading.Text = StepSheet.Heading(experiment, _stepIndex);
        _stepTitle.Text = step.Title;
        _materialSize = null;                   // known once the job is built
        try
        {
            ShowSheet();
        }
        catch (Exception)
        {
            _sheet.Clear();
            _job = null;
            _canSend = false;
            _pictureHolder.Visible = false;
            ShowStatus("Something went wrong showing this step. Tell Chris.", MessageKind.Error);
            UpdateButtons();
            KeepFocusOffSend();
            return;
        }

        BuildStepJob();
    }

    /// <summary>
    /// Builds the current step's job from the settings, the values and the stamp boxes, and shows
    /// its picture and status. The step's text is only written again when the size of the material changes.
    /// </summary>
    private void BuildStepJob()
    {
        if (_experiment is not Experiment experiment) return;
        ExperimentStep step = experiment.Steps[_stepIndex];
        _job = null;
        _settings = null;
        _context = null;
        _canSend = false;
        bool stamp = experiment.Number == StampExperiment.Number;
        _fieldGate.Rebuilt();                   // built from the boxes as they are now
        _stampFields.Settle();                  // so no pending change rebuilds it again later

        try
        {
            if (step.Build is null)
            {
                _pictureHolder.Visible = false;
                ShowStatus("", MessageKind.Neutral);
            }
            else
            {
                LaserSettings settings = _state.SettingsInUse();
                ExperimentValues values = _overrides.ValuesFor(experiment);
                StampInput? stampInput = stamp ? StampFromFields(settings, values) : null;
                ExperimentContext context = new(settings, values, stampInput) { MoveMm = _moveMm };
                LaserJob job = step.BuildJob(context);
                _settings = settings;
                _context = context;
                _job = job;
                _picture.ShowPicture(PenPalette.FillIn(job.Picture));      // no picture: the empty table
                _pictureHolder.Visible = true;
                ShowMaterialSize(MaterialSize.For(step, job, Moved));

                string? refusal = ExperimentSendCheck.LimitRefusal(job, _overrides.Limits);
                string? notReady = SendReadiness.NotReadyStatus(settings);
                string fontNote = stamp && !StampDrawing.IsInstalled(_stampFields.FontName) ? FontNotHere + " " : "";
                if (refusal is not null) ShowStatus(fontNote + refusal, MessageKind.Error);
                else if (notReady is not null) ShowStatus(fontNote + notReady + " Close this window first.", MessageKind.Warning);
                else ShowStatus($"{fontNote}Ready. Do the setup, then click Send step {_stepIndex + 1} to laser.", MessageKind.Ready);
                _canSend = _fieldGate.MaySend(refusal is null && notReady is null);
            }
        }
        catch (Exception e)
        {
            // Our own messages are written for the person; anything else is not, so it gets a plain sentence.
            // The window stays usable: pick another step.
            _job = null;
            _pictureHolder.Visible = false;
            bool ours = e is InvalidOperationException or NotSupportedException or InvalidDataException;
            string fallback = step.Build is null
                ? "Something went wrong showing this step. Tell Chris."
                : "Something went wrong building this step. Tell Chris.";
            ShowStatus(ours ? e.Message : fallback, MessageKind.Error);
        }

        UpdateButtons();
        KeepFocusOffSend();
    }

    /// <summary>
    /// The stamp from the boxes, drawn at the job's resolution with the margin and ring from the
    /// experiment's values. Empty text is refused here, before anything is drawn.
    /// </summary>
    private StampInput StampFromFields(LaserSettings settings, ExperimentValues values)
    {
        if (_stampFields.StampText.Length == 0) throw new InvalidOperationException(StampArtwork.EmptyTextMessage);
        MonoBitmap standing = StampDrawing.Draw(_stampFields.StampText, _stampFields.FontName, settings.Dpi, values.One("marginMm"), values.One("ringMm"));
        return new StampInput(standing, _stampFields.AngleDegrees, _stampFields.DepthMm, _stampFields.Mirror);
    }

    /// <summary>
    /// Moves the focus off Send (and off a button that just turned itself off), so Enter or Space
    /// never sends by accident. It goes to Next when there is one, otherwise to the list.
    /// </summary>
    private void KeepFocusOffSend()
    {
        if (ActiveControl != _send && ActiveControl is not Button { Enabled: false }) return;
        ActiveControl = _next.Enabled ? _next : _picker;
    }

    /// <summary>One problem as it is; several as a count and the first, so nothing is cut off mid-sentence.</summary>
    private static string ProblemsText(IReadOnlyList<string> problems) => problems.Count switch
    {
        0 => "",
        1 => problems[0],
        _ => $"{problems.Count} problems in {ExperimentOverrides.FileName}. The first: {problems[0]}",
    };

    /// <summary>Puts a new material size in the step's text. The same size leaves the text alone, so it does not jump while a stamp is typed.</summary>
    private void ShowMaterialSize(string? size)
    {
        if (size == _materialSize) return;
        _materialSize = size;
        ShowSheet();
    }

    /// <summary>Writes the step's text: bold headings, numbered lines, and the small line for Chris.</summary>
    private void ShowSheet()
    {
        _sheet.Clear();
        if (_experiment is not Experiment experiment) return;
        ExperimentStep step = experiment.Steps[_stepIndex];

        foreach (StepSection section in StepSheet.Sections(step, _materialSize, Moved))
        {
            if (section.Numbered)
            {
                Append(section.Heading + "\n", Theme.BoldFont);
                for (int i = 0; i < section.Lines.Count; i++)
                {
                    Append($"{i + 1}.\t{section.Lines[i]}\n", Theme.BodyFont, indent: true);
                }
            }
            else
            {
                if (section.Heading.Length > 0) Append(section.Heading + " ", Theme.BoldFont);
                Append(string.Join(" ", section.Lines) + "\n", Theme.BodyFont);
            }

            Append("\n", Theme.SmallFont);
        }

        Append(StepSheet.ForChris(experiment, step, _overrides.ValuesFor(experiment)), Theme.SmallFont, color: Theme.MutedText);
        _sheet.SelectionStart = 0;
        _sheet.ScrollToCaret();
    }

    private void Append(string text, Font font, bool indent = false, Color? color = null)
    {
        _sheet.SelectionStart = _sheet.TextLength;
        _sheet.SelectionLength = 0;
        _sheet.SelectionFont = font;
        _sheet.SelectionColor = color ?? Theme.PanelText;
        // A numbered line wraps under its own text, not under its number.
        _sheet.SelectionIndent = indent ? LogicalToDeviceUnits(12) : 0;
        _sheet.SelectionHangingIndent = indent ? LogicalToDeviceUnits(28) : 0;
        _sheet.SelectionTabs = indent ? [LogicalToDeviceUnits(28)] : [];
        _sheet.AppendText(text);
    }

    // ---- sending ----

    private async Task SendAsync()
    {
        if (!_canSend || !_fieldGate.MaySend(jobReady: true) || _sending || _experiment is not Experiment experiment || _job is not LaserJob job || _settings is not LaserSettings settings) return;

        // Checked again here, so nothing past the limits can go out whatever led up to it.
        SendDecision decision = ExperimentSendCheck.Decide(job, _overrides.Limits, _lastSent, _sendLog);
        if (decision.Kind == SendDecisionKind.Refuse)
        {
            ShowStatus(decision.Message, MessageKind.Error);
            KeepFocusOffSend();
            return;
        }

        if (decision.Kind == SendDecisionKind.Ask && !SendQuestion.Ask(this, decision.Message))
        {
            KeepFocusOffSend();
            return;
        }

        _sending = true;
        UpdateButtons();
        try
        {
            string logName = $"{experiment.Name}, step {_stepIndex + 1}";
            bool startAfter = experiment.Steps[_stepIndex].StartAfterSending;
            if (await _sender.SendAsync(settings, job, logName, ShowStatus, _status.ShowPercent, startAfterSending: startAfter))
            {
                _lastSent.Remember(job.Bytes, DateTimeOffset.Now);
                _placeInUse = _stepIndex + 1 < experiment.Steps.Count && experiment.Steps[_stepIndex + 1].SamePiece;
            }
        }
        finally
        {
            _sending = false;
            // Turning the stamp boxes back on raises a change they held during the send, which
            // builds the job. Anything still owed after that is built here, so it happens once.
            UpdateButtons();
            if (_fieldGate.SendFinished()) BuildStepJob();
            KeepFocusOffSend();
        }
    }

    // ---- messages and colors ----

    private void ShowStatus(string text, MessageKind kind) => _status.ShowMessage(text, kind);

    /// <summary>Nothing moves while a job is on its way; Send works only when the step's job is ready.</summary>
    private void UpdateButtons()
    {
        int steps = _experiment?.Steps.Count ?? 0;
        _picker.Enabled = !_sending;
        _stampFields.Enabled = !_sending;
        _back.Enabled = !_sending && _stepIndex > 0;
        _next.Enabled = !_sending && _stepIndex < steps - 1;
        if (!_picture.Dragging) ShowMoving();        // not in the middle of a drag

        bool enabled = _canSend && !_sending;
        _send.Enabled = enabled;
        _send.BackColor = enabled ? Theme.SendBack : Theme.SendDisabledBack;
        _send.ForeColor = enabled ? Theme.SendText : Theme.SendDisabledText;
        _send.FlatAppearance.BorderColor = enabled ? Theme.SendEdge : Theme.SendDisabledBack;
    }

    /// <summary>Draws a line of the list: headings bold and gray, experiments indented under them.</summary>
    private void DrawPickerItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _entries.Count) return;
        ExperimentMenuEntry entry = _entries[e.Index];
        bool inBox = (e.State & DrawItemState.ComboBoxEdit) != 0;
        Rectangle bounds = e.Bounds;
        TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

        if (entry.IsHeading)
        {
            using SolidBrush back = new(_picker.BackColor);
            e.Graphics.FillRectangle(back, bounds);
            TextRenderer.DrawText(e.Graphics, entry.Text, Theme.BoldFont, bounds, Theme.MutedText, flags);
            return;
        }

        e.DrawBackground();
        int indent = inBox ? 0 : LogicalToDeviceUnits(18);
        Rectangle text = new(bounds.X + indent, bounds.Y, bounds.Width - indent, bounds.Height);
        TextRenderer.DrawText(e.Graphics, entry.Text, Theme.BodyFont, text, e.ForeColor, flags);
        e.DrawFocusRectangle();
    }

    /// <summary>Sets every color that is ours. The rest follows Windows' light or dark setting by itself.</summary>
    private void ApplyColors()
    {
        _barEdge.BackColor = Theme.Edge;
        _sheet.BackColor = BackColor;
        _sheet.ForeColor = Theme.PanelText;
        _overrideNote.Recolor();
        _status.Recolor();
        ShowSheet();                            // the text's colors are set as it is written
        UpdateButtons();
    }

    /// <summary>Windows switched between light and dark (or changed its colors) while the window was open.</summary>
    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        ApplyColors();
    }
}
