using System.Globalization;
using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Laser;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Sim.Jobs;

/// <summary>
/// Reads a job the way the laser does: byte by byte, following the head. Written from
/// docs/job-format.md, not from <see cref="JobWriter"/>, so a mistake in the writer shows up
/// here as a wrong picture or a problem in the log.
///
/// It never throws on a bad job. What it cannot read becomes a note and it carries on where
/// that makes sense. What the real laser does with a bad job is not known.
/// </summary>
public sealed class JobInterpreter
{
    private const byte Esc = 0x1B;
    private const double MmPerInch = 25.4;

    /// <summary>
    /// The laser's X zero is this far left of the table: 490 pixels at 500 DPI in the captured
    /// job (24 mm of run-up and 1 mm of offset, less a pixel).
    /// </summary>
    public const double TableLeftMm = 490 * MmPerInch / 500;

    /// <summary>
    /// Slack for the edge checks: a pixel of rounding, and the few tenths of a millimetre the
    /// X offset varies between resolutions.
    /// </summary>
    private const double EdgeSlackMm = 0.5;

    /// <summary>The laser's memory, from the manual. What it does with a larger job is not known.</summary>
    private const int MemoryBytes = 16 * 1024 * 1024;

    /// <summary>
    /// How many shapes ahead the laser reads. On 2026-12-21 (experiment 27 version 1) 16 squares went
    /// out before each new set of settings: the first 6 fit their own, the other 10 the new set.
    /// </summary>
    private const int ShapesReadAhead = 10;

    /// <summary>A badly broken job would otherwise fill the log.</summary>
    private const int MostProblems = 12;

    private static readonly string[] ShapeCommands = ["CI", "AA", "AR", "EA", "ER", "EW", "BZ", "BR"];

    private readonly byte[] _job;
    private readonly LaserBeliefs _beliefs;
    private readonly List<MotionStep> _moves = [];
    private readonly List<RunNote> _notes = [];
    private readonly HashSet<string> _said = [];

    private readonly List<int> _selections = [];    // where in the moves each pen selection's work starts

    private int _at;                    // the next byte to read
    private string _name = "(no name)";
    private int _dpi = 500;
    private double _x, _y;              // the head, in machine pixels; fractional only if the head started somewhere odd
    private SettingPlaces _places;
    private int _pen = 1;
    private int _airMask = 65535;
    private int? _speed;                // a VS waiting for its FS
    private bool _penDown, _relative, _placed, _inRaster, _gray, _ended, _stop, _pairsComing;
    private byte[]? _row;               // a row waiting for the move that sweeps it
    private int _problems;
    private PanelChange _panel = PanelChange.None;
    private int? _panelPen;

    private JobInterpreter(byte[] job, SettingPlaces places, Point2 head, LaserBeliefs beliefs)
    {
        _job = job;
        _beliefs = beliefs;
        _places = beliefs.PlacesCarryOver ? places : places.FromTheStart();
        (_x, _y) = ((head.X + TableLeftMm) / PitchMm, head.Y / PitchMm);
    }

    /// <summary>Where the head sits when it is home. That this is the laser's zero, and not the table's corner, is assumed.</summary>
    public static Point2 Home { get; } = new(-TableLeftMm, 0);

    private double PitchMm => MmPerInch / _dpi;

    private Point2 Head => new(_x * PitchMm - TableLeftMm, _y * PitchMm);

    /// <summary>Works out everything a job will do.</summary>
    /// <param name="places">The laser's setting places before the job.</param>
    /// <param name="head">Where the head is before the job.</param>
    /// <param name="panel">A speed or power set on the panel, or null.</param>
    /// <param name="panelPen">The one pen <paramref name="panel"/> counts for, or null for all of them.</param>
    public static JobRun Read(byte[] job, SettingPlaces places, Point2 head, LaserBeliefs beliefs, PanelChange? panel = null, int? panelPen = null)
    {
        JobInterpreter reader = new(job, places, head, beliefs) { _panel = panel ?? PanelChange.None, _panelPen = panelPen };
        return reader.Run();
    }

    /// <summary>The job's name, for the panel's list.</summary>
    public static string NameOf(byte[] job)
    {
        int start = job.AsSpan().IndexOf("\x1b%N"u8);
        if (start < 0) return "(no name)";
        start += 3;
        int length = job.AsSpan(start).IndexOf(Esc);
        return length <= 0 ? "(no name)" : Encoding.Latin1.GetString(job, start, length);
    }

    private JobRun Run()
    {
        if (_job.Length > MemoryBytes)
            Guess($"This job is {_job.Length / 1048576.0:0.0} MB and the laser's memory is 16 MB. Whether the real one runs it is not known.");
        if (_places.NextPlace != 1)
        {
            Guess($"The settings of this job start at place {_places.NextPlace}, not 1, because an earlier job did not send a full set of 16. " +
                  "Every pen gets another pen's settings. Switch the laser off and on to clear it.");
        }

        while (_at < _job.Length && !_ended && !_stop) ReadNext();

        FinishPairs();
        if (_row is not null) Problem("The job ends with an engraved row that is never swept.");
        if (!_ended && !_stop) Problem("The job has no end (PG). The real laser would probably wait for the rest of it.");
        if (_ended && _at < _job.Length) Problem($"There are {_job.Length - _at:N0} bytes after the end of the job. They are ignored here.");
        if (_places.NextPlace != 1)
            Guess($"This job leaves the settings at place {_places.NextPlace}. The next job will come out with its settings moved along.");

        ApplyPanel();
        CheckEdges();
        return new JobRun(_name, MotionPlanner.Schedule(_moves), _places, Head, _notes);
    }

    /// <summary>Puts the panel's speed and power over the job's own.</summary>
    private void ApplyPanel()
    {
        if (_panel.IsNone) return;
        Guess($"The speed or power was changed on the panel. Here that replaces {(_panelPen is int pen ? $"pen {pen}'s" : "every pen's")} setting. " +
              "What the real laser does with it is not known.");
        Dictionary<SettingPlaces, SettingPlaces> changed = [];
        for (int i = 0; i < _moves.Count; i++)
        {
            SettingPlaces places = _moves[i].Places;
            if (!changed.TryGetValue(places, out SettingPlaces? over)) changed[places] = over = places.With(_panel, _panelPen);
            _moves[i] = _moves[i] with { Places = over };
        }
    }

    // ---- reading ----

    private void ReadNext()
    {
        if (_job[_at] == Esc && StartsWith("%N"))
        {
            int end = Array.IndexOf(_job, Esc, _at + 1);
            if (end < 0)
            {
                Break("The job's name never ends.");
                return;
            }
            _name = NameOf(_job);
            _at = end;
            return;
        }
        if (_job[_at] == Esc && StartsWith("*b") && RowLengthAt(_at + 3) is (int length, int payload))
        {
            ReadRow(length, payload);
            return;
        }

        int semicolon = Array.IndexOf(_job, (byte)';', _at);
        if (semicolon < 0)
        {
            Break($"The job breaks off in the middle of a command, at byte {_at:N0}.");
            return;
        }
        string command = Encoding.Latin1.GetString(_job, _at, semicolon - _at);
        _at = semicolon + 1;
        if (command.StartsWith((char)Esc)) DoEscape(command[1..]);
        else Do(command);
    }

    private void DoEscape(string command)
    {
        switch (command)
        {
            case "%A":
                _inRaster = true;
                _gray = false;
                return;
            case "%D":
                _inRaster = true;
                _gray = true;
                return;
            case "%E":
                _inRaster = false;
                return;
            case "IN":
                _penDown = false;
                return;
            case "*b1M":
                return;
        }
        if (command.StartsWith("*t", StringComparison.Ordinal) && command.EndsWith('R') && int.TryParse(command[2..^1], out int dpi))
        {
            SetDpi(dpi);
            return;
        }
        // Tied to PPI in a way that is not understood yet (job-format.md, section 11). Our jobs always send the same.
        if (command.StartsWith("*U", StringComparison.Ordinal) || command.StartsWith("*M", StringComparison.Ordinal)) return;
        Problem($"Unknown command ESC {Shown(command)}.");
    }

    private void Do(string command)
    {
        if (command.Length < 2 || !char.IsAsciiLetterUpper(command[0]) || !char.IsAsciiLetterUpper(command[1]))
        {
            Problem($"Unreadable data in the job: {Shown(command)}.");
            return;
        }
        string op = command[..2], text = command[2..];
        if (op is not ("VS" or "FS")) FinishPairs();
        if (ShapeCommands.Contains(op))
        {
            Guess($"The job tries the shape command {op}. Whether the laser knows it is not known (experiment 22), so nothing is drawn here.");
            _penDown = false;
            return;
        }
        if (op == "PI") return;                                         // PPI: Auto or a number; its effect is open
        if (Numbers(text) is not int[] numbers)
        {
            Problem($"Unreadable numbers in {Shown(command)}.");
            return;
        }

        switch (op)
        {
            case "VS" when numbers.Length == 1:
                _speed = numbers[0];
                break;
            case "FS" when numbers.Length == 1:
                TakePair(numbers[0]);
                break;
            case "RS" when numbers.Length == 1:
                _airMask = numbers[0];
                if (_airMask != 65535) Guess("The job switches the air off for some pens. Whether the laser obeys that is not known (experiment 7).");
                break;
            case "SC" when numbers.Length == 4:
                SetDpi(numbers[1]);
                break;
            case "IP":
                break;
            case "SP" when numbers.Length == 1:
                SelectPen(numbers[0]);
                break;
            case "PG":
                _ended = true;
                break;
            case "PU":
                _penDown = false;
                MoveAll(numbers);
                break;
            case "PD":
                _penDown = true;
                MoveAll(numbers);
                break;
            case "PR":
                _relative = true;
                MoveAll(numbers);
                break;
            case "PA":
                _relative = false;
                MoveAll(numbers);
                break;
            default:
                Problem($"Unknown command {Shown(command)}.");
                break;
        }
    }

    private void TakePair(int power)
    {
        if (_speed is not int speed)
        {
            Problem("A power (FS) came with no speed (VS) before it. It is ignored here.");
            return;
        }
        _speed = null;
        if (speed is < 1 or > 1000 || power is < 0 or > 100)
        {
            Problem($"Speed {speed / 10.0:0.0}% and power {power}% are outside what the laser takes.");
            (speed, power) = (Math.Clamp(speed, 1, 1000), Math.Clamp(power, 0, 100));
        }
        _places = _places.With(new PenSetting(speed, power), _beliefs.ZeroPowerKeepsLast);
        _pairsComing = true;
    }

    private void SelectPen(int pen)
    {
        if (pen is < 1 or > MercuryMachine.Pens)
        {
            Problem($"The job asks for pen {pen}. The laser has 16, so it keeps the one it has.");
            return;
        }
        _pen = pen;
        if (_selections.Count == 0 || _selections[^1] != _moves.Count) _selections.Add(_moves.Count);
    }

    /// <summary>
    /// After a block of pairs partway through the job: work the laser had read but not drawn gets
    /// the new settings too. Never the job's first shape: with one square before the new settings,
    /// that square came out right (experiment 19).
    /// </summary>
    private void FinishPairs()
    {
        if (!_pairsComing) return;
        _pairsComing = false;
        if (!_beliefs.ReadsAhead) return;
        int first = Math.Max(1, _selections.Count - ShapesReadAhead);
        if (first >= _selections.Count) return;

        Guess($"The job sends new settings partway. The last {_selections.Count - first} shapes before them burn with the new ones here, " +
              "as the real laser seemed to do (experiment 27 version 1).");
        for (int i = _selections[first]; i < _moves.Count; i++) _moves[i] = _moves[i] with { Places = _places };
    }

    /// <summary>A change of resolution keeps the head where it is on the table.</summary>
    private void SetDpi(int dpi)
    {
        if (dpi is < 50 or > 2000)
        {
            Problem($"A resolution of {dpi} DPI makes no sense. It is ignored here.");
            return;
        }
        (_x, _y) = (_x * dpi / _dpi, _y * dpi / _dpi);
        _dpi = dpi;
    }

    // ---- moving ----

    private void MoveAll(int[] numbers)
    {
        if (numbers.Length % 2 != 0)
        {
            Problem("A move has an x with no y.");
            return;
        }
        for (int i = 0; i < numbers.Length; i += 2) Move(numbers[i], numbers[i + 1]);
    }

    private void Move(int x, int y)
    {
        if (!_placed)
        {
            if (_relative) StartRelative();
            _placed = true;
        }
        double toX = _relative ? _x + x : x, toY = _relative ? _y + y : y;
        Point2 from = Head;
        EngravedRow? row = TakeRow(toX - _x, toY - _y);
        (_x, _y) = (toX, toY);

        MotionKind kind = row is not null ? MotionKind.Engrave : _penDown && !_inRaster ? MotionKind.Cut : MotionKind.Travel;
        if (kind != MotionKind.Travel && _places.KeptPower(_pen))
        {
            Guess($"Pen {_pen} is set to power 0, but power 0 does not turn the laser off (experiment 3). " +
                  $"It burns here with the power that place had before, {_places[_pen].PowerPercent}%, which is what the real one seems to do.");
        }
        else if (kind != MotionKind.Travel && _places[_pen].PowerPercent == 0)
        {
            Guess($"Pen {_pen} works at power 0. Nothing is burned here, but the real laser has burned at power 0 (experiment 3).");
        }
        _moves.Add(new MotionStep(kind, from, Head, _places, _pen, (_airMask >> (_pen - 1) & 1) != 0, row));
    }

    private void StartRelative()
    {
        Guess(_beliefs.HomesFirst
            ? "The job starts from wherever the head is. Here the head goes home first; the real laser may not (experiment 18)."
            : "The job starts from wherever the head is. The real laser may go home first (experiment 18).");
        if (_beliefs.HomesFirst) (_x, _y) = (0, 0);
    }

    // ---- engraved rows ----

    private void ReadRow(int length, int payload)
    {
        if (_row is not null) Problem("Two engraved rows with no move between them. The first is lost here.");
        _row = null;
        if (length > _job.Length - payload)
        {
            Break("The job breaks off in the middle of an engraved row.");
            return;
        }
        _at = payload + length;
        if (!_inRaster)
        {
            Problem("An engraved row came outside the engraving part of the job. It is left out here.");
            return;
        }
        _row = Unpack(_job.AsSpan(payload, length));
        if (_row is null) Problem("An engraved row is damaged: its length and its contents do not agree. It is left out here.");
    }

    /// <summary>Two bytes of length, then (count, value) pairs, then 00 00. Null when that does not add up.</summary>
    private byte[]? Unpack(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 4 || payload.Length % 2 != 0) return null;
        byte[] row = new byte[(payload[0] << 8) | payload[1]];
        int filled = 0;
        for (int i = 2; i < payload.Length - 2; i += 2)
        {
            int count = payload[i];
            if (count == 0 || filled + count > row.Length) return null;
            row.AsSpan(filled, count).Fill(payload[i + 1]);
            filled += count;
        }
        bool terminated = payload[^2] == 0 && payload[^1] == 0;
        return terminated && filled == row.Length && (_gray || row.Length % 8 == 0) ? row : null;
    }

    /// <summary>The waiting row, turned to read left to right, if this move is the sweep that goes with it.</summary>
    private EngravedRow? TakeRow(double dx, double dy)
    {
        if (_row is not byte[] sent) return null;
        _row = null;
        EngravedRow row = new(sent, _gray, PitchMm);
        if (dy != 0 || Math.Abs(dx) != row.PixelCount)
        {
            Problem($"An engraved row of {row.PixelCount} pixels is followed by a move of {dx:0}, {dy:0}. It is left out here.");
            return null;
        }
        if (_gray && _places[_pen].PowerPercent < 100)
        {
            Guess(_beliefs.GrayIsShareOfPen
                ? "3D shades are taken as a share of the pen's power. They are more likely powers of their own (experiment 26)."
                : "3D shades are taken as powers of their own. That is likely, not certain (experiment 26).");
        }
        if (dx > 0) return row;

        Array.Reverse(sent);                                            // swept right to left
        if (!_gray)
        {
            for (int i = 0; i < sent.Length; i++) sent[i] = MirrorBits(sent[i]);
        }
        return row;
    }

    private static byte MirrorBits(byte value)
    {
        int mirrored = 0;
        for (int bit = 0; bit < 8; bit++) mirrored |= (value >> bit & 1) << (7 - bit);
        return (byte)mirrored;
    }

    // ---- checks on the whole job ----

    private void CheckEdges()
    {
        foreach (MotionStep move in _moves)
        {
            // Only where a move goes: the first one starts where the last job left the head.
            if (move.To.X < Home.X - EdgeSlackMm || move.To.Y < -EdgeSlackMm)
                Problem("The head is sent past its home end. The real one would hit the stop.");
            if (move.To.X > MercuryMachine.TableXmm + EdgeSlackMm)
                Guess("The head goes past the right edge of the table. Whether the laser has room there is not known.");

            if (move.Kind == MotionKind.Travel) continue;
            double left = Math.Min(move.From.X, move.To.X), right = Math.Max(move.From.X, move.To.X);
            double back = Math.Min(move.From.Y, move.To.Y), front = Math.Max(move.From.Y, move.To.Y);
            if (move.Row is EngravedRow row)
            {
                if (row.Burning() is not (int first, int last)) continue;
                right = left + (last + 1) * row.PitchMm;
                left += first * row.PitchMm;
            }
            if (left < -EdgeSlackMm || right > MercuryMachine.TableXmm + EdgeSlackMm ||
                back < -EdgeSlackMm || front > MercuryMachine.TableYmm + EdgeSlackMm)
            {
                Problem("Part of the job burns outside the table.");
            }
        }
    }

    // ---- small things ----

    private void Problem(string text)
    {
        if (_problems == MostProblems || !_said.Add(text)) return;
        _problems++;
        _notes.Add(new RunNote(RunNoteKind.Problem, _problems == MostProblems ? "There are more problems in this job. Only the first few are listed." : text));
    }

    /// <summary>A problem after which nothing in the job can be trusted.</summary>
    private void Break(string text)
    {
        Problem(text);
        _stop = true;
    }

    private void Guess(string text)
    {
        if (_said.Add(text)) _notes.Add(new RunNote(RunNoteKind.Guess, text));
    }

    /// <summary>A piece of the job made fit to show in a log line.</summary>
    private static string Shown(string text)
    {
        string plain = new(text.Take(24).Select(c => c is >= ' ' and <= '~' ? c : '?').ToArray());
        return $"\"{plain}{(text.Length > 24 ? "..." : "")}\"";
    }

    /// <summary>Whole numbers with commas between them. Empty text is no numbers; null means unreadable.</summary>
    private static int[]? Numbers(string text)
    {
        if (text.Length == 0) return [];
        string[] parts = text.Split(',');
        int[] numbers = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i])) return null;
        }
        return numbers;
    }

    private bool StartsWith(string text) =>
        _at + 1 + text.Length <= _job.Length && Encoding.Latin1.GetString(_job, _at + 1, text.Length) == text;

    /// <summary>The byte count of an "ESC*b{n}W" row whose digits start here, and where its bytes begin. Null when it is not a row.</summary>
    private (int Length, int Payload)? RowLengthAt(int digits)
    {
        int end = digits;
        while (end < _job.Length && char.IsAsciiDigit((char)_job[end])) end++;
        if (end == digits || end - digits > 7 || end >= _job.Length || _job[end] != (byte)'W') return null;
        return (int.Parse(Encoding.Latin1.GetString(_job, digits, end - digits), CultureInfo.InvariantCulture), end + 1);
    }
}
