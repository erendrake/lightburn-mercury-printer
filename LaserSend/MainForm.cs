// Laser Send: open (or drop) a LightBurn project, see what will be cut and engraved, click Send.
//
// The file is read again at the moment Send is clicked, so what goes to the laser is
// always the version that was last saved in LightBurn.
//
// NOTE: this window has not been built or run on Windows yet. It was written on a
// machine that cannot build Windows UI code and was compiled only against stand-ins
// for the Windows Forms types. See docs/testing.md.

using System.Drawing;
using System.Windows.Forms;
using MercuryTest;

namespace LaserSend;

static class UiProgram
{
    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm(args.FirstOrDefault()));
    }
}

sealed class MainForm : Form
{
    readonly Label _fileLabel = new() { AutoSize = true, Margin = new Padding(12, 10, 0, 0), Text = "No file open" };
    readonly Button _open = new() { Text = "Open LightBurn file...", AutoSize = true };
    readonly Button _send = new() { Text = "Send to laser", AutoSize = true, Enabled = false };
    readonly TextBox _report = new()
    {
        Multiline = true, ReadOnly = true, WordWrap = false, ScrollBars = ScrollBars.Both,
        Dock = DockStyle.Fill, Font = new Font("Consolas", 10f),
        Text = "Open a LightBurn file, or drag one onto this window.",
    };
    readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 28, Padding = new Padding(8, 6, 0, 0) };

    string? _path;

    public MainForm(string? initialFile)
    {
        Text = "Laser Send";
        ClientSize = new Size(860, 520);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
        bar.Controls.Add(_open);
        bar.Controls.Add(_send);
        bar.Controls.Add(_fileLabel);

        // The Fill control goes in first so the bars claim their edges before it.
        Controls.Add(_report);
        Controls.Add(bar);
        Controls.Add(_status);

        _open.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog
            {
                Filter = "LightBurn projects (*.lbrn2)|*.lbrn2|XPS printouts (*.oxps;*.xps)|*.oxps;*.xps|All files (*.*)|*.*",
            };
            if (dialog.ShowDialog(this) == DialogResult.OK) Open(dialog.FileName);
        };
        _send.Click += async (_, _) => await SendAsync();
        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        };
        DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files) Open(files[0]);
        };

        if (initialFile is not null) Shown += (_, _) => Open(initialFile);
    }

    void Open(string path)
    {
        _path = path;
        _fileLabel.Text = System.IO.Path.GetFileName(path);
        Prepare();
    }

    /// <summary>Reads the file and shows what it will do. Returns the job, or null if it can't be used.</summary>
    (Settings Settings, byte[] Job)? Prepare()
    {
        if (_path is null) return null;
        try
        {
            var settings = Settings.Load(null);
            var (job, report) = Converter.ConvertFile(settings, _path);
            _report.Text = report.ReplaceLineEndings();
            _status.Text = "Ready. Check the list, then click Send to laser.";
            _send.Enabled = true;
            return (settings, job);
        }
        catch (Exception e)
        {
            _report.Text = "This file can't be sent:" + Environment.NewLine + Environment.NewLine + e.Message;
            _status.Text = "";
            _send.Enabled = false;
            return null;
        }
    }

    async Task SendAsync()
    {
        var prepared = Prepare();                               // re-read, so we send what was last saved
        if (prepared is null) return;
        var (settings, job) = prepared.Value;

        _send.Enabled = _open.Enabled = false;
        _status.Text = "Sending...";
        try
        {
            await Task.Run(() => Sender.Send(settings, job));
            _status.Text = $"Sent at {DateTime.Now:t}. Press Start on the laser.";
        }
        catch (Exception e)
        {
            _status.Text = "Not sent: " + (e.InnerException?.Message ?? e.Message);
        }
        finally
        {
            _send.Enabled = _open.Enabled = true;
        }
    }
}
