using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.Experiments;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.MaterialTests;
using MercuryLaser.Sending;

namespace LaserSend;

/// <summary>
/// The Material test window, laid out like LightBurn's Material Test Generator: rows and columns
/// of squares, each at its own speed and power, with the numbers burned beside them.
///
/// The test can be dragged about on the table picture before it is sent.
///
/// LightBurn's Preview is the picture, always up to date. Its Start is Send, and Pause and Stop
/// are on the laser's own panel. There is no Frame, because the laser burns even at power 0.
/// LightBurn keeps the material, text and border settings in windows of their own; here they are
/// on the page.
///
/// A test that needs more than the laser's 16 settings is sent in parts. After each part the
/// window moves on to the next. Changing anything starts over at part 1.
/// </summary>
internal sealed class MaterialTestForm : Form
{
    private const int OuterMargin = 16;
    private const int PanelGap = 12;
    private const int CaptionHeight = 32;
    private const int RebuildPauseMs = 250;
    private const string GettingReady = "Getting the test ready...";

    private static readonly int[] DpiChoices = [.. MercuryMachine.DpiChoices.Order()];

    // ---- presets and title ----
    private readonly ComboBox _presets = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 400, Margin = new Padding(6, 5, 6, 0) };
    private readonly Button _savePreset = BarButton("Save...");
    private readonly Button _deletePreset = BarButton("Delete");
    private readonly TextBox _title = new() { Width = 260, MaxLength = 40, Margin = new Padding(6, 5, 0, 0) };

    // ---- the grid ----
    private readonly NumberField _rowCount = new(), _rowMin = new(), _rowMax = new(), _rowHeight = new(), _centerY = new();
    private readonly NumberField _columnCount = new(), _columnMin = new(), _columnMax = new(), _columnWidth = new(), _centerX = new();
    private readonly ComboBox _rowParam = ParamList(), _columnParam = ParamList();

    // ---- the settings LightBurn keeps behind three buttons ----
    private readonly ComboBox _mode = List();
    private readonly ComboBox _interval = List();
    private readonly CheckBox _use3D = new() { Text = "3D mode if big", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };
    private readonly NumberField _speed = new(), _power = new(), _passes = new(), _gap = new();
    private readonly CheckBox _textOn = new() { Text = "Enable text", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };
    private readonly NumberField _textSpeed = new(), _textPower = new();
    private readonly CheckBox _borderOn = new() { Text = "Enable border", AutoSize = true, Margin = new Padding(3, 5, 3, 3) };
    private readonly NumberField _borderSpeed = new(), _borderPower = new();

    // ---- the pictures ----
    private readonly JobPictureView _closeUp = new() { Dock = DockStyle.Fill, CloseUp = true };
    private readonly JobPictureView _table = new() { Dock = DockStyle.Bottom, Height = 230 };
    private readonly Label _where = new() { Dock = DockStyle.Bottom, Height = 98, Padding = new Padding(0, 6, 0, 0) };
    private readonly Button _frontLeft = new() { Text = "Move to the front left corner", Dock = DockStyle.Bottom, Height = 38 };

    // ---- along the bottom ----
    private readonly Button _back = new() { Text = "< Part", Dock = DockStyle.Fill, Font = Theme.BoldFont };
    private readonly Button _send = new() { Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, Font = Theme.SendFont };
    private readonly Button _next = new() { Text = "Part >", Dock = DockStyle.Fill, Font = Theme.BoldFont };
    private readonly MessageStrip _status = new(DockStyle.Bottom, MessageStrip.TwoLines, hideWhenEmpty: false);
    private readonly Panel _fields = new() { Dock = DockStyle.Left, Width = 640, AutoScroll = true };
    private readonly FlowLayoutPanel _bar;

    private readonly LocalState _state;
    private readonly MaterialTestStore _store;
    private readonly SendLog _sendLog;
    private readonly JobSendRunner _sender;
    private readonly ExperimentLimits _limits = ExperimentOverrides.Load(null).Limits;
    private readonly LastSentJob _lastSent = new();
    private readonly DisplayUnits _units;
    private readonly System.Windows.Forms.Timer _pause = new() { Interval = RebuildPauseMs };

    private bool _filling;                  // we are setting the boxes ourselves
    private MaterialTestParam _rowParamShown, _columnParamShown;
    private LaserSettings? _settings;       // what the test on hand was built with
    private MaterialTest? _test;            // null while the boxes are ahead of it, or when it cannot be built
    private int _part;                      // from 0
    private bool _canSend;
    private bool _sending;

    /// <param name="state">What was saved on the Settings page, and LightBurn's units.</param>
    /// <param name="store">The saved presets and the last test.</param>
    /// <param name="sendLog">The send log the main window uses.</param>
    /// <param name="activity">The activity diary the main window uses.</param>
    public MaterialTestForm(LocalState state, MaterialTestStore store, SendLog sendLog, ActivityLog activity)
    {
        _state = state;
        _store = store;
        _sendLog = sendLog;
        _sender = new JobSendRunner(sendLog, activity, this);
        _units = DisplayUnits.FromApiNames(state.LightBurnSpeedUnit, state.LightBurnDistanceUnit) ?? DisplayUnits.Default;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Laser Send: Material test";
        Font = Theme.BodyFont;
        ClientSize = new Size(1160, 820);
        MinimumSize = new Size(1060, 680);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;

        _mode.Items.AddRange([MaterialTestMode.Line, MaterialTestMode.Fill]);
        foreach (int dpi in DpiChoices) _interval.Items.Add(IntervalText(dpi));

        _bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(OuterMargin, 10, OuterMargin, 4) };
        _bar.Controls.AddRange([BarLabel("Presets"), _presets, _savePreset, _deletePreset, BarLabel("Title"), _title]);

        TableLayoutPanel groups = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
        groups.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        groups.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        groups.Controls.Add(Group("Vertical / Rows",
            ("Count:", _rowCount), ("Param:", _rowParam), ("Min:", _rowMin), ("Max:", _rowMax), ("Height:", _rowHeight), ("Y Center:", _centerY)), 0, 0);
        groups.Controls.Add(Group("Horizontal / Columns",
            ("Count:", _columnCount), ("Param:", _columnParam), ("Min:", _columnMin), ("Max:", _columnMax), ("Width:", _columnWidth), ("X Center:", _centerX)), 1, 0);
        groups.Controls.Add(Group("Material setting",
            ("Mode:", _mode), ("Speed:", _speed), ("Power:", _power), ("Passes:", _passes), ("Line interval:", _interval), ("Gap:", _gap), ("", _use3D)), 0, 1);
        groups.Controls.Add(Group("Text and border",
            ("", _textOn), ("Text speed:", _textSpeed), ("Text power:", _textPower), ("", _borderOn), ("Border speed:", _borderSpeed), ("Border power:", _borderPower)), 1, 1);
        _fields.Controls.Add(groups);

        Label caption = new()
        {
            Text = "What the laser will do", Dock = DockStyle.Top, Height = CaptionHeight, Font = Theme.BoldFont,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.PaperCaption,
        };
        Panel card = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(10), BackColor = Theme.PaperBack };
        card.Controls.Add(_closeUp);
        card.Controls.Add(_table);
        card.Controls.Add(caption);
        card.Resize += (_, _) => SharePictures(card);
        Panel pictures = new() { Dock = DockStyle.Fill, Padding = new Padding(PanelGap, 0, 0, 0) };
        pictures.Controls.Add(card);
        pictures.Controls.Add(_where);
        pictures.Controls.Add(_frontLeft);

        _send.FlatAppearance.BorderSize = 1;
        TableLayoutPanel buttons = new() { Dock = DockStyle.Bottom, Height = 70 + PanelGap, ColumnCount = 3, RowCount = 1, Padding = new Padding(0, PanelGap, 0, 0) };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        buttons.Controls.Add(_back, 0, 0);
        buttons.Controls.Add(_send, 1, 0);
        buttons.Controls.Add(_next, 2, 0);

        // Docked controls claim their edges in reverse order of adding.
        Panel body = new() { Dock = DockStyle.Fill, Padding = new Padding(OuterMargin, 4, OuterMargin, OuterMargin) };
        body.Controls.Add(pictures);
        body.Controls.Add(_fields);
        body.Controls.Add(buttons);
        body.Controls.Add(_status);
        Controls.Add(body);
        Controls.Add(_bar);
        _bar.TabIndex = 0;
        body.TabIndex = 1;
        _fields.TabIndex = 0;
        ResumeLayout(performLayout: true);

        FillPresets(null);
        ShowSpec(store.Last ?? MaterialTestPreset.BuiltIn[0].Spec);
        if (store.Last is null) _presets.SelectedIndex = 0;

        _presets.SelectedIndexChanged += (_, _) => PresetChosen();
        _savePreset.Click += (_, _) => SavePreset();
        _deletePreset.Click += (_, _) => DeletePreset();
        _frontLeft.Click += (_, _) => MoveToFrontLeft();
        _table.Moved += (_, e) => TestDragged(e);
        _title.TextChanged += (_, _) => Edited();
        foreach (NumberField field in new[]
                 {
                     _rowCount, _rowMin, _rowMax, _rowHeight, _centerY, _columnCount, _columnMin, _columnMax, _columnWidth, _centerX,
                     _speed, _power, _passes, _gap, _textSpeed, _textPower, _borderSpeed, _borderPower,
                 })
        {
            field.ValueChanged += (_, _) => Edited();
        }

        _rowParam.SelectedIndexChanged += (_, _) => ParamChanged(_rowParam, _rowMin, _rowMax, ref _rowParamShown);
        _columnParam.SelectedIndexChanged += (_, _) => ParamChanged(_columnParam, _columnMin, _columnMax, ref _columnParamShown);
        _mode.SelectedIndexChanged += (_, _) => Edited();
        _use3D.CheckedChanged += (_, _) => Edited();
        _interval.SelectedIndexChanged += (_, _) => Edited();
        _textOn.CheckedChanged += (_, _) => Edited();
        _borderOn.CheckedChanged += (_, _) => Edited();
        _pause.Tick += (_, _) => Rebuild();
        _back.Click += (_, _) => ShowPart(_part - 1);
        _next.Click += (_, _) => ShowPart(_part + 1);
        _send.Click += async (_, _) => await SendAsync();
        Load += (_, _) =>
        {
            Rebuild();
            ActiveControl = _presets;           // never Send: a stray Enter or Space must not send
        };
        FormClosing += (_, e) =>
        {
            if (_sending)
            {
                e.Cancel = true;                // closing would cut the job off
                ShowStatus("Wait until the job has gone to the laser, then close this window.", MessageKind.Warning);
                return;
            }

            _store.Last = SpecFromFields();
            _store.Save();
        };
        FormClosed += (_, _) => _pause.Dispose();
    }

    /// <summary>The table gets the bigger share of the card, because the test is dragged on it.</summary>
    private void SharePictures(Control card)
    {
        int room = card.ClientSize.Height - card.Padding.Vertical - LogicalToDeviceUnits(CaptionHeight);
        _table.Height = Math.Max(0, Math.Min(_table.HeightFor(card.ClientSize.Width - card.Padding.Horizontal), room * 3 / 5));
    }

    /// <summary>Esc closes, as it does LightBurn's window.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        bool listOpen = new[] { _presets, _rowParam, _columnParam, _mode, _interval }.Any(list => list.DroppedDown);
        if (keyData != Keys.Escape || listOpen) return base.ProcessCmdKey(ref msg, keyData);
        Close();
        return true;
    }

    // ---- presets ----

    private void FillPresets(string? select)
    {
        _filling = true;
        _presets.Items.Clear();
        foreach (MaterialTestPreset preset in _store.All()) _presets.Items.Add(preset.Name);
        _presets.SelectedIndex = select is null ? -1 : _presets.FindStringExact(select);
        _filling = false;
        UpdateButtons();
    }

    private void PresetChosen()
    {
        if (_filling || _presets.SelectedIndex < 0) return;
        ShowSpec(_store.All()[_presets.SelectedIndex].Spec);
        Rebuild();
    }

    private void SavePreset()
    {
        string current = _presets.SelectedItem as string ?? "";
        using PresetNameForm ask = new(MaterialTestStore.IsBuiltIn(current) ? "" : current);
        if (ask.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            bool saved = _store.SavePreset(ask.PresetName, SpecFromFields());
            FillPresets(ask.PresetName);
            ShowStatus(saved ? $"Saved as \"{ask.PresetName}\"." : "The preset could not be written to this computer. It is gone when Laser Send closes.",
                saved ? MessageKind.Good : MessageKind.Error);
        }
        catch (InvalidOperationException e)
        {
            ShowStatus(e.Message, MessageKind.Error);
        }
    }

    private void DeletePreset()
    {
        if (_presets.SelectedItem is not string name || MaterialTestStore.IsBuiltIn(name)) return;
        if (!SendQuestion.Ask(this, $"Delete the preset \"{name}\"?")) return;
        _store.DeletePreset(name);
        FillPresets(null);
    }

    // ---- between the boxes and the test ----

    private void ShowSpec(MaterialTestSpec spec)
    {
        _filling = true;
        _title.Text = spec.Title;
        _rowCount.Setup("", 1, MaterialTestBuilder.MostRowsOrColumns, 0, 1, spec.Rows.Count);
        _columnCount.Setup("", 1, MaterialTestBuilder.MostRowsOrColumns, 0, 1, spec.Columns.Count);
        _rowParam.SelectedItem = _rowParamShown = spec.Rows.Param;
        _columnParam.SelectedItem = _columnParamShown = spec.Columns.Param;
        SetupValue(_rowMin, spec.Rows.Param, spec.Rows.Min);
        SetupValue(_rowMax, spec.Rows.Param, spec.Rows.Max);
        SetupValue(_columnMin, spec.Columns.Param, spec.Columns.Min);
        SetupValue(_columnMax, spec.Columns.Param, spec.Columns.Max);
        SetupLength(_rowHeight, MaterialTestBuilder.SmallestSquareMm, MaterialTestBuilder.BiggestSquareMm, spec.Rows.SizeMm);
        SetupLength(_columnWidth, MaterialTestBuilder.SmallestSquareMm, MaterialTestBuilder.BiggestSquareMm, spec.Columns.SizeMm);
        SetupLength(_gap, MaterialTestBuilder.SmallestGapMm, MaterialTestBuilder.BiggestGapMm, spec.GapMm);
        SetupLength(_centerX, 0, MercuryMachine.TableXmm, spec.CenterXmm);
        SetupLength(_centerY, 0, MercuryMachine.TableYmm, spec.CenterYmm);
        _mode.SelectedItem = spec.Mode;
        _interval.SelectedIndex = Math.Max(0, Array.IndexOf(DpiChoices, spec.FillDpi));
        _use3D.Checked = spec.Use3D;
        SetupValue(_speed, MaterialTestParam.Speed, spec.SpeedMmPerSecond);
        SetupValue(_power, MaterialTestParam.Power, spec.Power);
        SetupValue(_passes, MaterialTestParam.Passes, spec.Passes);
        _textOn.Checked = spec.Text.Enabled;
        SetupValue(_textSpeed, MaterialTestParam.Speed, spec.Text.SpeedMmPerSecond);
        SetupValue(_textPower, MaterialTestParam.Power, spec.Text.Power);
        _borderOn.Checked = spec.Border.Enabled;
        SetupValue(_borderSpeed, MaterialTestParam.Speed, spec.Border.SpeedMmPerSecond);
        SetupValue(_borderPower, MaterialTestParam.Power, spec.Border.Power);
        _filling = false;
    }

    private MaterialTestSpec SpecFromFields() => new()
    {
        Title = _title.Text,
        Rows = new((int)_rowCount.Number, _rowParamShown, ValueOf(_rowMin, _rowParamShown), ValueOf(_rowMax, _rowParamShown), LengthOf(_rowHeight)),
        Columns = new((int)_columnCount.Number, _columnParamShown, ValueOf(_columnMin, _columnParamShown), ValueOf(_columnMax, _columnParamShown), LengthOf(_columnWidth)),
        GapMm = LengthOf(_gap),
        CenterXmm = LengthOf(_centerX),
        CenterYmm = LengthOf(_centerY),
        Mode = (MaterialTestMode)_mode.SelectedItem!,
        SpeedMmPerSecond = ValueOf(_speed, MaterialTestParam.Speed),
        Power = _power.Number,
        Passes = (int)_passes.Number,
        FillDpi = DpiChoices[_interval.SelectedIndex],
        Use3D = _use3D.Checked,
        Text = new(_textOn.Checked, ValueOf(_textSpeed, MaterialTestParam.Speed), _textPower.Number),
        Border = new(_borderOn.Checked, ValueOf(_borderSpeed, MaterialTestParam.Speed), _borderPower.Number),
    };

    /// <summary>Another thing to change along the rows or columns: its numbers mean something else, so start from sensible ones.</summary>
    private void ParamChanged(ComboBox list, NumberField min, NumberField max, ref MaterialTestParam shown)
    {
        if (_filling || list.SelectedItem is not MaterialTestParam param || param == shown) return;
        shown = param;
        (double low, double high) = param switch
        {
            MaterialTestParam.Speed => (5.0, 50.0),
            MaterialTestParam.Power => (10.0, 100.0),
            _ => (1.0, 3.0),
        };
        _filling = true;
        SetupValue(min, param, low);
        SetupValue(max, param, high);
        _filling = false;
        Edited();
    }

    private void SetupValue(NumberField field, MaterialTestParam param, double value)
    {
        switch (param)
        {
            case MaterialTestParam.Speed:
                double per = _units.Speed.PerMillimetrePerSecond;
                int decimals = Decimals(_units.Speed.Format);
                double smallest = Math.Pow(10, -decimals);
                field.Setup(_units.Speed.Label, Math.Max(smallest, Math.Ceiling(MercuryMachine.SlowestSpeedMmPerSecond * per / smallest) * smallest),
                    Math.Floor(MercuryMachine.TopSpeedMmPerSecond * per / smallest) * smallest, decimals, Math.Max(smallest, per >= 1 ? per : smallest * 10), value * per);
                break;
            case MaterialTestParam.Power:
                field.Setup("%", 1, 100, 0, 1, value);
                break;
            default:
                field.Setup("", 1, MaterialTestBuilder.MostPasses, 0, 1, value);
                break;
        }
    }

    private void SetupLength(NumberField field, double leastMm, double mostMm, double mm)
    {
        double per = _units.Distance.PerMillimetre;
        bool inches = _units.Distance == DistanceUnit.Inches;
        // Rounded inward, so either end is still allowed once turned back into millimetres.
        double smallest = inches ? 0.001 : 0.01;
        field.Setup(_units.Distance.Label, Math.Ceiling(leastMm * per / smallest - 1e-6) * smallest, Math.Floor(mostMm * per / smallest + 1e-6) * smallest,
            inches ? 3 : 2, inches ? 0.05 : 1, mm * per);
    }

    private double ValueOf(NumberField field, MaterialTestParam param) =>
        param == MaterialTestParam.Speed ? field.Number / _units.Speed.PerMillimetrePerSecond : field.Number;

    private double LengthOf(NumberField field) => field.Number / _units.Distance.PerMillimetre;

    private static int Decimals(string format) => format.Contains('.') ? format.Length - format.IndexOf('.') - 1 : 0;

    /// <summary>A box changed: the test on hand no longer matches, so it cannot be sent until it is built again.</summary>
    private void Edited()
    {
        if (_filling) return;
        _canSend = false;
        _test = null;
        LetTestMove();
        ShowStatus(GettingReady, MessageKind.Neutral);
        UpdateButtons();
        _pause.Stop();
        _pause.Start();
    }

    private void Rebuild()
    {
        _pause.Stop();
        _test = null;
        _part = 0;
        _where.Text = "";
        try
        {
            _settings = _state.SettingsInUse();
            _test = MaterialTestBuilder.Build(_settings, SpecFromFields(), _units);
            _where.Text = _test.Where;
        }
        catch (Exception e)
        {
            bool ours = e is InvalidOperationException or NotSupportedException or InvalidDataException;
            _canSend = false;
            _closeUp.ShowPicture(null);
            _table.ShowPicture(null);
            LetTestMove();
            ShowStatus(ours ? e.Message : "Something went wrong making this test. Tell Chris.", MessageKind.Error);
            UpdateButtons();
            KeepFocusOffSend();
            return;
        }

        ShowPart(0);
    }

    /// <summary>
    /// The test can be dragged before the first part is sent. After that a slip of the mouse would
    /// put the rest somewhere else on the material; going back to part 1 allows it again.
    /// </summary>
    private void LetTestMove() => _table.LetMove(_sending || _part > 0 ? null : _test?.Box);

    private void MoveToFrontLeft()
    {
        MaterialTestSpec spec = SpecFromFields();
        try
        {
            // Built in the middle of the table, where it fits if it fits anywhere, to learn its size.
            LaserSettings settings = _state.SettingsInUse();
            (double widthMm, double depthMm) = MaterialTestBuilder.Size(settings, spec, _units);
            _filling = true;
            SetupLength(_centerX, 0, MercuryMachine.TableXmm, ExperimentLayout.LeftMm + widthMm / 2);
            SetupLength(_centerY, 0, MercuryMachine.TableYmm, ExperimentLayout.FrontMarginMm + depthMm / 2);
        }
        catch (InvalidOperationException e)
        {
            ShowStatus(e.Message, MessageKind.Error);
            return;
        }
        finally
        {
            _filling = false;
        }

        Rebuild();
    }

    /// <summary>The numbers follow the test while it is dragged, and it is built again once let go.</summary>
    private void TestDragged(PictureMovedEventArgs moved)
    {
        if (_test is not MaterialTest test || _settings is not LaserSettings settings) return;
        _canSend = false;                       // the job on hand is for the old place
        UpdateButtons();
        double tableDepthMm = Math.Min(settings.WorkspaceHeightMm, MercuryMachine.TableYmm);
        _filling = true;
        SetupLength(_centerX, 0, MercuryMachine.TableXmm, test.LeftMm + test.WidthMm / 2 + moved.ByMm.X);
        SetupLength(_centerY, 0, MercuryMachine.TableYmm, tableDepthMm - test.TopMm - test.DepthMm / 2 - moved.ByMm.Y);
        _filling = false;
        if (moved.LetGo) Rebuild();
        else ShowStatus("Let go where the material is.", MessageKind.Neutral);
    }

    // ---- the parts ----

    /// <summary>Shows one part of the test and whether it can be sent.</summary>
    private void ShowPart(int part, string? sent = null)
    {
        if (_test is not MaterialTest test || _settings is not LaserSettings settings || part < 0 || part >= test.Parts.Count) return;
        _part = part;
        _closeUp.ShowPicture(test.CloseUp(part));
        _table.ShowPicture(test.Picture(part));
        LetTestMove();

        string? refusal = ExperimentSendCheck.LimitRefusal(test.Parts[part], _limits);
        string? notReady = SendReadiness.NotReadyStatus(settings);
        _canSend = refusal is null && notReady is null;
        if (refusal is not null) ShowStatus(refusal, MessageKind.Error);
        else if (sent is not null) ShowStatus(sent, MessageKind.Good);
        else if (notReady is not null) ShowStatus(notReady + " Close this window first.", MessageKind.Warning);
        else if (part > 0) ShowStatus($"Part {part + 1} is in black. The material must not have moved since part {part}.", MessageKind.Ready);
        else if (test.Notes.Count > 0) ShowStatus(string.Join(" ", test.Notes), MessageKind.Warning);
        else if (test.Parts.Count > 1)
        {
            ShowStatus($"The laser holds {MercuryMachine.Pens} settings at a time, so this test takes {test.Parts.Count} parts, each with its own " +
                       "Send and Start. Drag the test on the table to where the material is before you send part 1.", MessageKind.Ready);
        }
        else ShowStatus("Ready. Drag the test on the table to where the material is, then click Send. Stay with the laser while it runs.", MessageKind.Ready);

        UpdateButtons();
        KeepFocusOffSend();
    }

    private async Task SendAsync()
    {
        if (!_canSend || _sending || _test is not MaterialTest test || _settings is not LaserSettings settings) return;
        LaserJob job = test.Parts[_part];
        SendDecision decision = ExperimentSendCheck.Decide(job, _limits, _lastSent, _sendLog);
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

        int number = _part + 1, parts = test.Parts.Count;
        bool sent = false;
        _sending = true;
        LetTestMove();
        UpdateButtons();
        try
        {
            string logName = parts > 1 ? $"Material test, part {number} of {parts}" : "Material test";
            sent = await _sender.SendAsync(settings, job, logName, ShowStatus, _status.ShowPercent);
            if (sent) _lastSent.Remember(job.Bytes, DateTimeOffset.Now);
        }
        finally
        {
            _sending = false;
            LetTestMove();
            UpdateButtons();
            KeepFocusOffSend();
        }

        if (sent && number < parts)
        {
            ShowPart(_part + 1, $"Part {number} of {parts} sent. Press Start on the laser. When it has stopped, leave the material exactly " +
                                $"where it is and click Send part {number + 1}.");
        }
    }

    /// <summary>Moves the focus off Send, so Enter or Space never sends by accident.</summary>
    private void KeepFocusOffSend()
    {
        if (ActiveControl != _send && ActiveControl is not Button { Enabled: false }) return;
        ActiveControl = _presets;
    }

    private void ShowStatus(string text, MessageKind kind) => _status.ShowMessage(text, kind);

    private void UpdateButtons()
    {
        int parts = _test?.Parts.Count ?? 1;
        _bar.Enabled = _fields.Enabled = _frontLeft.Enabled = !_sending;
        _deletePreset.Enabled = _presets.SelectedItem is string name && !MaterialTestStore.IsBuiltIn(name);
        _back.Enabled = !_sending && _test is not null && _part > 0;
        _next.Enabled = !_sending && _test is not null && _part < parts - 1;
        _send.Text = parts > 1 ? $"Send part {_part + 1} of {parts} to laser" : "Send to laser";

        // What the rows or columns change is not also a fixed setting.
        bool Changes(MaterialTestParam param) => _rowParamShown == param || _columnParamShown == param;
        _speed.Enabled = !Changes(MaterialTestParam.Speed);
        _power.Enabled = !Changes(MaterialTestParam.Power);
        _passes.Enabled = !Changes(MaterialTestParam.Passes);
        _interval.Enabled = _use3D.Enabled = _mode.SelectedItem is MaterialTestMode.Fill;
        _textSpeed.Enabled = _textPower.Enabled = _title.Enabled = _textOn.Checked;
        _borderSpeed.Enabled = _borderPower.Enabled = _borderOn.Checked;

        bool enabled = _canSend && !_sending;
        _send.Enabled = enabled;
        _send.BackColor = enabled ? Theme.SendBack : Theme.SendDisabledBack;
        _send.ForeColor = enabled ? Theme.SendText : Theme.SendDisabledText;
        _send.FlatAppearance.BorderColor = enabled ? Theme.SendEdge : Theme.SendDisabledBack;
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        _status.Recolor();
        UpdateButtons();
    }

    // ---- building the page ----

    private string IntervalText(int dpi)
    {
        double interval = Length.MillimetresPerInch / dpi * _units.Distance.PerMillimetre;
        return $"{interval.ToString(_units.Distance == DistanceUnit.Inches ? "0.0000" : "0.000", CultureInfo.CurrentCulture)} {_units.Distance.Label} ({dpi} DPI)";
    }

    private static ComboBox List() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };

    private static ComboBox ParamList()
    {
        ComboBox list = List();
        list.Width = 130;
        list.Items.AddRange([MaterialTestParam.Speed, MaterialTestParam.Power, MaterialTestParam.Passes]);
        return list;
    }

    private static Button BarButton(string text) => new() { Text = text, AutoSize = true, Padding = new Padding(6, 1, 6, 1), Margin = new Padding(0, 2, 6, 0) };

    private static Label BarLabel(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 9, 0, 0), Font = Theme.BoldFont };

    private static GroupBox Group(string title, params (string Label, Control Field)[] lines)
    {
        TableLayoutPanel table = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Padding = new Padding(0, 2, 0, 0) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (int i = 0; i < lines.Length; i++)
        {
            table.Controls.Add(new Label { Text = lines[i].Label, AutoSize = true, Anchor = AnchorStyles.Right }, 0, i);
            lines[i].Field.Anchor = AnchorStyles.Left;
            table.Controls.Add(lines[i].Field, 1, i);
        }

        GroupBox group = new() { Text = title, Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8, 4, 8, 4), Margin = new Padding(0, 0, 8, 8) };
        group.Controls.Add(table);
        return group;
    }
}
