using System.Drawing;
using System.Windows.Forms;
using MercuryLaser.Sim.Jobs;

namespace LaserSim;

/// <summary>What has happened, newest at the bottom. Guesses are amber and problems red.</summary>
internal sealed class LogView : RichTextBox
{
    private const int LongestText = 200_000;

    public LogView()
    {
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        BackColor = SystemColors.Window;
        ForeColor = SystemColors.WindowText;
        Font = new Font("Segoe UI", 10f);
        DetectUrls = false;
        TabStop = false;
    }

    public void Add(RunNote note)
    {
        if (TextLength > LongestText) Clear();
        bool dark = Application.IsDarkModeEnabled;
        (string mark, Color color) = note.Kind switch
        {
            RunNoteKind.Guess => ("Not sure: ", dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(146, 64, 14)),
            RunNoteKind.Problem => ("Problem: ", dark ? Color.FromArgb(248, 113, 113) : Color.FromArgb(185, 28, 28)),
            _ => ("", SystemColors.WindowText),
        };
        SelectionStart = TextLength;
        SelectionLength = 0;
        SelectionColor = color;
        AppendText($"{(TextLength > 0 ? "\n" : "")}{DateTime.Now:HH:mm:ss}  {mark}{note.Text}");
        ScrollToCaret();
    }
}
