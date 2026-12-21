using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Experiments;

namespace LaserSend;

/// <summary>
/// Three short questions about the experiment step that was just sent: what it was burned on,
/// whether the laser was restarted just before, and what happened. Skip leaves without
/// saving, and any question may be left blank.
/// </summary>
internal sealed class ResultForm : Form
{
    private const int FieldWidth = 560;

    private readonly FieldBox _material = new(FieldWidth);
    private readonly RadioButton _yes = Choice("Yes");
    private readonly RadioButton _no = Choice("No");
    private readonly RadioButton _notSure = Choice("Not sure");
    private readonly TextBox _happened = new()
    {
        Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Size = new Size(FieldWidth, 120), Margin = new Padding(3),
    };
    private readonly MessageStrip _problem = new(DockStyle.None, MessageStrip.TwoLines, hideWhenEmpty: true) { Width = FieldWidth };
    private readonly Button _save = new() { Text = "Save", Size = new Size(130, 42), Margin = new Padding(10, 0, 0, 0), Font = Theme.BoldFont };
    private readonly Button _skip = new() { Text = "Skip", Size = new Size(130, 42), Margin = new Padding(10, 0, 3, 0), DialogResult = DialogResult.Cancel };

    private readonly ExperimentResult _blank;
    private readonly ExperimentResultLog _log;

    /// <param name="blank">The step that was sent. Its material is what was typed last time, to save typing it again.</param>
    /// <param name="log">Where the answers go.</param>
    public ResultForm(ExperimentResult blank, ExperimentResultLog log)
    {
        _blank = blank;
        _log = log;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "What happened?";
        Font = Theme.BodyFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        FlowLayoutPanel choices = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0) };
        choices.Controls.AddRange([_yes, _no, _notSure]);

        // Right to left, so Skip ends up in the corner with Save beside it, as on the Settings page.
        FlowLayoutPanel buttons = new()
        {
            FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Right, Margin = new Padding(0, 16, 0, 0),
        };
        buttons.Controls.Add(_skip);
        buttons.Controls.Add(_save);

        FlowLayoutPanel page = new()
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(24, 16, 24, 20),
        };
        page.Controls.Add(new Label { Text = $"{blank.Step}, sent at {blank.SentAt:t}", AutoSize = true, Margin = new Padding(0), UseMnemonic = false });
        page.Controls.Add(Heading("What material was it on?"));
        page.Controls.Add(_material);
        page.Controls.Add(Heading("Did you switch the laser off and on just before it?"));
        page.Controls.Add(choices);
        page.Controls.Add(Heading("What happened? A few words are enough."));
        page.Controls.Add(_happened);
        page.Controls.Add(_problem);
        page.Controls.Add(buttons);
        Controls.Add(page);
        CancelButton = _skip;
        ResumeLayout(performLayout: true);

        _material.Value = blank.Material;
        _save.Click += (_, _) => Save();
    }

    /// <summary>The material as typed, to offer again for the next step.</summary>
    public string Material => _material.Value.Trim();

    private void Save()
    {
        RestartAnswer restarted = _yes.Checked ? RestartAnswer.Yes : _no.Checked ? RestartAnswer.No
                                : _notSure.Checked ? RestartAnswer.NotSure : RestartAnswer.NotAnswered;
        ExperimentResult result = _blank with { Material = Material, Restarted = restarted, WhatHappened = _happened.Text.Trim() };
        if (!result.IsEmpty && !_log.Add(result))
        {
            _problem.ShowMessage("This could not be saved. Write it on paper for Chris, then click Skip.", MessageKind.Warning);
            return;
        }

        DialogResult = DialogResult.OK;
    }

    private static RadioButton Choice(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 3, 24, 3) };

    private static Label Heading(string text) => new() { Text = text, AutoSize = true, Font = Theme.BoldFont, Margin = new Padding(0, 16, 0, 4) };
}
