using System.Windows.Forms;

namespace LaserSend;

/// <summary>The yes-or-no question both windows ask before a send that needs a second thought.</summary>
internal static class SendQuestion
{
    private const string Title = "Laser Send";

    /// <summary>Asks <paramref name="question"/>. No is the default, so sending is always on purpose.</summary>
    public static bool Ask(IWin32Window owner, string question)
    {
        DialogResult answer = MessageBox.Show(owner, question, Title,
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        return answer == DialogResult.Yes;
    }
}
