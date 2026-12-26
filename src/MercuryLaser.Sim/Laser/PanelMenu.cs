namespace MercuryLaser.Sim.Laser;

/// <summary>
/// The FUNCTION menu: a question, then for most of them a choice. The wording is from the
/// manual and firmware 2.28. The choices are kept when the laser is switched off.
/// </summary>
public sealed class PanelMenu
{
    private const string ChangeWith = "Change: \u25B2 or \u25BC";

    private static readonly IReadOnlyDictionary<MenuItem, string> Questions = new Dictionary<MenuItem, string>
    {
        [MenuItem.MemoryBuffer] = "Set memory buffer ?",
        [MenuItem.TablePosition] = "Z init/AF position?",
        [MenuItem.DeleteAll] = "Delete all files ?",
        [MenuItem.Lens] = "Select lens ?",
        [MenuItem.PowerRamp] = "Set power ramp ?",
        [MenuItem.Unit] = "Select unit ?",
        [MenuItem.EofAlarm] = "Set EOF alarm ?",
        [MenuItem.TuneFocus] = "Tune (Autofocusing)?",
        [MenuItem.Setup] = "Select setup #1-16 ?",
        [MenuItem.BaudRate] = "Select baud rate ?",
        [MenuItem.DataBits] = "Set Data bit/parity?",
        [MenuItem.Language] = "Select Language ?",
    };

    private static readonly IReadOnlyDictionary<MenuItem, string[]> Choices = new Dictionary<MenuItem, string[]>
    {
        [MenuItem.MemoryBuffer] = ["Multiple/100 files", "Single/1 file", "Single/No Repeat"],
        [MenuItem.Lens] = ["1.5inch (38.1mm)", "2.0inch (50.8mm)", "2.5inch (63.5mm)", "4.0inch (101.6mm)"],
        [MenuItem.PowerRamp] = ["Enable", "Disable"],
        [MenuItem.Unit] = ["Metric (mm)", "English (inch)"],
        [MenuItem.EofAlarm] = ["Enable", "Disable"],
        [MenuItem.Setup] = [.. Enumerable.Range(1, 16).Select(number => $"Setup # {number}")],
        [MenuItem.BaudRate] = ["9600  bps", "19200 bps", "38400 bps", "57600 bps"],
        [MenuItem.DataBits] = ["7 bits no parity", "7 bits even parity", "7 bits odd parity", "8 bits no parity", "8 bits even parity", "8 bits odd parity"],
        [MenuItem.Language] = ["English", "Deutsch", "Italiano", "Turkce", "Japanese"],
    };

    // The manual's defaults. Dad's machine may be set otherwise.
    private readonly Dictionary<MenuItem, int> _chosen = Choices.Keys.ToDictionary(item => item, item => item switch
    {
        MenuItem.Lens => 1,
        MenuItem.BaudRate or MenuItem.DataBits => 3,
        _ => 0,
    });

    private bool _answering;            // past the question, at its choices or at "Are you sure ?"
    private int _choice;

    /// <summary>The question on the screen, or null when the menu is closed.</summary>
    public MenuItem? Item { get; private set; }

    /// <summary>True in either of the two modes that run a job as it arrives.</summary>
    public bool SingleFile => _chosen[MenuItem.MemoryBuffer] != 0;

    /// <summary>The setup that SPEED and POWER change while the laser is stopped, 1 to 16.</summary>
    public int Setup => _chosen[MenuItem.Setup] + 1;

    /// <summary>Whether positions show in inches.</summary>
    public bool Inches => _chosen[MenuItem.Unit] == 1;

    /// <summary>Whether the end of a job beeps.</summary>
    public bool EofAlarm => _chosen[MenuItem.EofAlarm] == 0;

    /// <summary>The current choice of an item that has choices, as the screen shows it.</summary>
    public string Chosen(MenuItem item) => Choices[item][_chosen[item]];

    /// <summary>Opens the menu, or goes to the next question. After the last one it closes.</summary>
    public void Next()
    {
        _answering = false;
        Item = Item switch
        {
            null => MenuItem.MemoryBuffer,
            MenuItem.Language => null,
            MenuItem item => item + 1,
        };
    }

    public void Close()
    {
        Item = null;
        _answering = false;
    }

    /// <summary>The arrows: another choice.</summary>
    public void Change(int direction)
    {
        if (Item is MenuItem item && _answering && Choices.TryGetValue(item, out string[]? choices))
            _choice = (_choice - direction + choices.Length) % choices.Length;
    }

    /// <summary>ENTER. Returns the item that was just settled, or null when there is still something to answer.</summary>
    public MenuItem? Enter()
    {
        if (Item is not MenuItem item) return null;
        bool choosing = Choices.ContainsKey(item);
        if (!_answering && (choosing || item == MenuItem.DeleteAll))
        {
            _answering = true;
            _choice = choosing ? _chosen[item] : 0;
            return null;
        }
        if (choosing) _chosen[item] = _choice;
        Next();
        return item;
    }

    /// <summary>The four lines on the screen.</summary>
    public string[] Read()
    {
        if (Item is not MenuItem item) return ["", "", "", ""];
        if (_answering && item == MenuItem.DeleteAll) return ["Are you sure ?", "Sure: ENTER", "No: ESC", ""];
        if (_answering) return [Choices[item][_choice], "Ok: ENTER", ChangeWith, ""];
        return [Questions[item], "Yes: ENTER", "End operation: ESC", item == MenuItem.Language ? "" : Questions[item + 1]];
    }
}
