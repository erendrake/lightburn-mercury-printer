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
/// that makes sense. Firmware 2.28 skips most bad data without a word (docs/firmware/commands.md); here it is always said.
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

    /// <summary>
    /// How much line work waits in the laser's queues, in its own 16-bit words, when it reads new settings. The
    /// queue sizes in firmware 2.28 give 8 to 11 outlined squares. This is the 10 seen on the wood on
    /// 2026-12-21 (experiment 27 version 1), at 29 words a square and one for the last pen up.
    /// </summary>
    private const int WordsWaiting = 295;

    /// <summary>The same for engraving: 20 rows of two moves (firmware 2.28).</summary>
    private const int RowWordsWaiting = 200;

    /// <summary>Moves already handed to the motors, which no new setting reaches (firmware 2.28).</summary>
    private const int MovesUnderWay = 20;

    private const int MoveWords = 5;
    private const int SelectWords = 2;

    /// <summary>What <c>ESC %E</c> sets the speed to until a pen is selected (firmware 2.28).</summary>
    private const int SpeedAfterEngraving = 500;

    /// <summary>The longest row firmware 2.28 has room to unpack.</summary>
    private const int LongestRow = 30_363;

    /// <summary>The resolutions the laser has a dot clock for (the manual and firmware 2.28).</summary>
    private static readonly int[] KnownDpi = [2000, 1000, 600, 500, 300, 250, 200];

    /// <summary>A badly broken job would otherwise fill the log.</summary>
    private const int MostProblems = 12;

    private static readonly string[] ShapeCommands = ["CI", "AA", "AR", "EA", "ER", "EW", "BZ", "BR"];

    /// <summary>Degrees to a piece of a circle, unless the job says otherwise.</summary>
    private const double ChordDegrees = 5;

    private readonly byte[] _job;
    private readonly LaserBeliefs _beliefs;
    private readonly List<MotionStep> _moves = [];
    private readonly List<RunNote> _notes = [];
    private readonly HashSet<string> _said = [];

    private readonly List<QueuedMove> _queued = []; // one for each of _moves
    private int _words;                 // queue words so far
    private int _selectWord;            // where in them the pen was last selected
    private int _strokes;               // moves and pen changes so far

    private int _at;                    // the next byte to read
    private string _name = "(no name)";
    private int _dpi = 500;
    private double _x, _y;              // the head, in machine pixels; fractional only if the head started somewhere odd
    private SettingPlaces _places;      // as the latest VS and FS left them
    private SettingPlaces _bound;       // as the work gets them: a speed counts from the next SP
    private int _pen = 1;
    private int _rampMask = 65535;
    private int _newSpeeds, _newPowers; // in the block of settings being read
    private bool _penDown, _relative, _placed, _inRaster, _gray, _ended, _stop, _penChosen, _speedReset, _hasCut;
    private readonly bool _ownSettings; // the job starts with ESC %N, so its settings count and not the panel's
    private byte[]? _row;               // a row waiting for the move that sweeps it
    private int _problems;
    private readonly SettingPlaces _before;

    private JobInterpreter(byte[] job, SettingPlaces places, Point2 head, LaserBeliefs beliefs, IReadOnlyList<PenSetting>? setups)
    {
        _job = job;
        _beliefs = beliefs;
        _before = places;
        _ownSettings = setups is null || job.AsSpan().IndexOf("\x1b%N"u8) >= 0;
        _places = _ownSettings ? beliefs.PlacesCarryOver ? places : places.FromTheStart() : SettingPlaces.Of(setups!);
        _bound = _places;
        (_x, _y) = ((head.X + TableLeftMm) / PitchMm, head.Y / PitchMm);
    }

    /// <summary>Where the head sits when it is home. That this is the laser's zero, and not the table's corner, is assumed.</summary>
    public static Point2 Home { get; } = new(-TableLeftMm, 0);

    private double PitchMm => MmPerInch / _dpi;

    private Point2 Head => new(_x * PitchMm - TableLeftMm, _y * PitchMm);

    /// <summary>Works out everything a job will do.</summary>
    /// <param name="places">The laser's setting places before the job.</param>
    /// <param name="head">Where the head is before the job.</param>
    /// <param name="setups">The 16 setups kept in the panel. They count for a job that does not start with <c>ESC %N</c>, as ours always do.</param>
    public static JobRun Read(byte[] job, SettingPlaces places, Point2 head, LaserBeliefs beliefs, IReadOnlyList<PenSetting>? setups = null) =>
        new JobInterpreter(job, places, head, beliefs, setups).Run();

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
        if (!_ownSettings) Guess("This job does not start the way GCC's driver starts one (ESC %N), so its own settings are ignored and the panel's 16 setups are used.");
        if (_places.NextSpeedPlace != 1 || _places.NextPowerPlace != 1)
        {
            Guess($"The settings of this job start at {PlaceNames()}, not 1, because an earlier job did not send a full set of 16. " +
                  "Every pen gets another pen's settings. Switch the laser off and on to clear it.");
        }

        while (_at < _job.Length && !_ended && !_stop) ReadNext();

        FinishSettings();
        if (_row is not null) Problem("The job ends with an engraved row that is never swept.");
        if (!_ended && !_stop) Problem("The job has no end (PG). The real laser would probably wait for the rest of it.");
        if (_ended && _at < _job.Length) Problem($"There are {_job.Length - _at:N0} bytes after the end of the job. They are ignored here.");
        if (_places.NextSpeedPlace != 1 || _places.NextPowerPlace != 1)
            Guess($"This job leaves the settings at {PlaceNames()}. The next job will come out with its settings moved along.");

        CheckEdges();
        return new JobRun(_name, MotionPlanner.Schedule(_moves), _ownSettings ? _places : _before, Head, _notes);
    }

    private string PlaceNames() => _places.NextSpeedPlace == _places.NextPowerPlace
        ? $"place {_places.NextSpeedPlace}"
        : $"place {_places.NextSpeedPlace} for speed and {_places.NextPowerPlace} for power";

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
                if (_hasCut) Guess("Engraving comes after a cut. Firmware 2.28 would probably refuse the rows with \"Command error\". They are engraved here.");
                return;
            case "%D":
                _inRaster = true;
                _gray = true;
                return;
            case "%E":
                _inRaster = false;
                if (_beliefs.EngravingEndResetsSpeed && _bound[_pen].SpeedTenths != SpeedAfterEngraving)
                {
                    _bound = _bound.WithPenAt(_pen, SpeedAfterEngraving);
                    _speedReset = true;
                }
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
            if (!KnownDpi.Contains(dpi)) Guess($"The laser has no {dpi} DPI. Firmware 2.28 would time the dots as for 200, so engraving would come out the wrong width. It is drawn right here.");
            return;
        }
        // The laser's pulse timing (docs/firmware/power.md). Our jobs always send the same.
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
        if (op is not ("VS" or "FS")) FinishSettings();
        if (op == "PI") return;                                         // only shown on the screen
        if (Numbers(text) is not int[] numbers)
        {
            Problem($"Unreadable numbers in {Shown(command)}.");
            return;
        }
        if (ShapeCommands.Contains(op))
        {
            DrawShape(op, numbers);
            return;
        }

        switch (op)
        {
            case "VS" when numbers.Length == 1:
                TakeSpeed(numbers[0]);
                break;
            case "FS" when numbers.Length == 1:
                TakePower(numbers[0]);
                break;
            case "RS" when numbers.Length == 1:
                _rampMask = numbers[0];
                if (_rampMask != 65535)
                    Guess("The job sends an RS mask of its own. In firmware 2.28 that switches the power ramp per pen, for lines. We used to take it for the air (experiment 7).");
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
                SetPen(down: false);
                MoveAll(numbers);
                break;
            case "PD":
                SetPen(down: true);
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

    private void TakeSpeed(int speed)
    {
        if (speed is < 1 or > 1000)
        {
            Problem($"Speed {speed / 10.0:0.0}% is outside what the laser takes. It is refused, and the speeds after it each go in a place too early.");
            return;
        }
        if (!_ownSettings) return;
        _places = _places.WithSpeed(speed);
        _newSpeeds++;
    }

    private void TakePower(int power)
    {
        if (power is < 0 or > 100)
        {
            Problem($"Power {power}% is outside what the laser takes.");
            power = Math.Clamp(power, 0, 100);
        }
        if (!_ownSettings) return;
        _places = _places.WithPower(power, _beliefs.ZeroPowerKeepsLast);
        _newPowers++;
    }

    /// <summary>Selecting a pen also lifts it, and is the moment its speed is looked up.</summary>
    private void SelectPen(int pen)
    {
        SetPen(down: false);
        if (pen is < 1 or > MercuryMachine.Pens)
        {
            Problem($"The job asks for pen {pen}. The laser has 16, so it keeps the one it has.");
            return;
        }
        _pen = pen;
        _bound = _places;
        _penChosen = true;
        _speedReset = false;
        _selectWord = _words;
        _words += SelectWords;
    }

    private void SetPen(bool down)
    {
        if (_penDown == down) return;
        _penDown = down;
        _words++;
        _strokes++;
    }

    /// <summary>
    /// After a block of settings. They go straight into the 16 places, ahead of the work still in the laser's
    /// queues: a move gets its power when it is handed to the motors, and its speed when the pen
    /// selection before it comes out of the queue. So settings sent partway reach work sent earlier.
    /// </summary>
    private void FinishSettings()
    {
        if (_newSpeeds + _newPowers == 0) return;
        if (_newSpeeds != _newPowers)
            Problem($"The job sends {_newSpeeds} speeds (VS) and {_newPowers} powers (FS) together. A power with no speed, or the other way round, puts every later job out of step.");
        _newSpeeds = _newPowers = 0;
        _bound = _penChosen ? _places.WithPenAt(_pen, _bound[_pen].SpeedTenths) : _places;
        if (!_beliefs.ReadsAhead) return;

        int reached = 0;
        for (int i = 0; i < _moves.Count; i++)
        {
            QueuedMove queued = _queued[i];
            int waiting = _moves[i].InEngraving ? RowWordsWaiting : WordsWaiting;
            if (queued.Stroke < MovesUnderWay || _words - queued.Word > waiting) continue;
            bool speedToo = _words - queued.SelectWord <= waiting && !queued.SpeedReset;
            SettingPlaces places = speedToo ? _places : _places.WithPenAt(_moves[i].Pen, _moves[i].Places[_moves[i].Pen].SpeedTenths);
            _moves[i] = _moves[i] with { Places = places };
            if (_moves[i].Kind != MotionKind.Travel) reached++;
        }
        if (reached > 0)
        {
            Guess($"The job sends new settings partway. The last {reached} lines or rows before them were still waiting in the laser, so they burn " +
                  "with the new ones here, as the real laser seemed to do (experiment 27 version 1).");
        }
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
        Place();
        double toX = _relative ? _x + x : x, toY = _relative ? _y + y : y;
        EngravedRow? row = TakeRow(toX - _x, toY - _y);
        Go(toX, toY, row is not null ? MotionKind.Engrave : _penDown && !_inRaster ? MotionKind.Cut : MotionKind.Travel, row);
    }

    /// <summary>Before the first move: a relative one needs to know where the head is.</summary>
    private void Place()
    {
        if (!_placed && _relative) StartRelative();
        _placed = true;
    }

    private void Go(double toX, double toY, MotionKind kind, EngravedRow? row = null)
    {
        Point2 from = Head;
        (_x, _y) = (toX, toY);
        if (kind != MotionKind.Travel && _bound.KeptPower(_pen))
        {
            Guess($"Pen {_pen} is set to power 0, but power 0 does not turn the laser off (experiment 3). " +
                  $"It burns here with the power that place had before, {_bound[_pen].PowerPercent}%, which is what the real one seems to do.");
        }
        else if (kind != MotionKind.Travel && _bound[_pen].PowerPercent == 0)
        {
            Guess($"Pen {_pen} works at power 0. Nothing is burned here, but the real laser has burned at power 0 (experiment 3).");
        }
        if (kind == MotionKind.Cut)
        {
            _hasCut = true;
            if (_speedReset)
            {
                Guess($"Lines follow the engraving with no pen selected in between. In firmware 2.28 the end of the engraving sets the speed to 50%, " +
                      $"so they run at 50% here and not at {_places[_pen].SpeedTenths / 10.0:0.0}%. The old driver sends jobs this way too.");
            }
        }
        _queued.Add(new QueuedMove(_words, _selectWord, _strokes, _speedReset));
        _words += MoveWords;
        _strokes++;
        _moves.Add(new MotionStep(kind, from, Head, _bound, _pen, (_rampMask >> (_pen - 1) & 1) != 0, row) { InEngraving = _inRaster });
    }

    // ---- shapes ----

    /// <summary>
    /// Circles, arcs, boxes and wedges, as firmware 2.28 draws them. Angles go from the x axis
    /// toward the y axis, which is toward the front of the table.
    /// </summary>
    private void DrawShape(string op, int[] numbers)
    {
        if (op is "BZ" or "BR" || !_beliefs.KnowsShapes)
        {
            Guess(_beliefs.KnowsShapes
                ? $"The job tries the curve command {op}. Firmware 2.28 does not have it, so nothing is drawn (experiment 22)."
                : $"The job tries the shape command {op}. Nothing is drawn here. Firmware 2.28 does know most of them (experiment 22).");
            return;
        }
        int needed = op switch { "CI" => 1, "EA" or "ER" => 2, _ => 3 };
        if (numbers.Length < needed)
        {
            Problem($"The shape command {op} has too few numbers. It is ignored.");
            return;
        }
        Guess($"The job draws a shape with {op}. It is drawn the way firmware 2.28 does it; the real laser has not been tried (experiment 22).");
        Place();
        double x = _x, y = _y, chord = numbers.Length > needed ? Math.Clamp(numbers[needed], 1, 120) : ChordDegrees;
        switch (op)
        {
            case "CI":
                Go(x + numbers[0], y, MotionKind.Travel);
                Arc(x, y, 360, chord);
                Go(x, y, _penDown ? MotionKind.Cut : MotionKind.Travel);
                if (_penDown) Guess("The circle was drawn with the pen down, so firmware 2.28 also burns a line from its rim to its centre.");
                break;
            case "AA":
                Arc(numbers[0], numbers[1], numbers[2], chord);
                break;
            case "AR":
                Arc(x + numbers[0], y + numbers[1], numbers[2], chord);
                break;
            case "EW":
                double from = numbers[1] * Math.PI / 180;
                Go(x + numbers[0] * Math.Cos(from), y + numbers[0] * Math.Sin(from), MotionKind.Cut);
                Arc(x, y, numbers[2], chord);
                Go(x, y, MotionKind.Cut);
                break;
            default:
                double farX = op == "ER" ? x + numbers[0] : numbers[0], farY = op == "ER" ? y + numbers[1] : numbers[1];
                Go(farX, y, MotionKind.Cut);
                Go(farX, farY, MotionKind.Cut);
                Go(x, farY, MotionKind.Cut);
                Go(x, y, MotionKind.Cut);
                break;
        }
    }

    /// <summary>Cuts round a centre from where the head is, in straight pieces.</summary>
    private void Arc(double centerX, double centerY, double sweep, double chord)
    {
        double radius = Math.Sqrt((_x - centerX) * (_x - centerX) + (_y - centerY) * (_y - centerY));
        double start = Math.Atan2(_y - centerY, _x - centerX);
        int pieces = (int)Math.Ceiling(Math.Min(360, Math.Abs(sweep)) / chord);
        for (int i = 1; i <= pieces; i++)
        {
            double angle = start + Math.Clamp(sweep, -360, 360) * Math.PI / 180 * i / pieces;
            Go(centerX + radius * Math.Cos(angle), centerY + radius * Math.Sin(angle), MotionKind.Cut);
        }
    }

    private void StartRelative()
    {
        Guess(_beliefs.HomesFirst
            ? "The job starts from wherever the head is. Here the head goes home first; firmware 2.28 does not (experiment 18)."
            : "The job starts from wherever the head is, as in firmware 2.28. The real laser has not been tried (experiment 18).");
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
        if (length >= 2 && (_job[payload] << 8 | _job[payload + 1]) > LongestRow)
            Guess($"An engraved row is longer than the {LongestRow:N0} bytes firmware 2.28 has room for.");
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
        if (_gray && _bound[_pen].PowerPercent < 100)
        {
            Guess(_beliefs.GrayIsShareOfPen
                ? "3D shades are taken as a share of the pen's power. They are powers of their own in firmware 2.28, and seem to be on the real laser (experiment 26)."
                : "3D shades are taken as powers of their own, as in firmware 2.28. The pen's power does not change them (experiment 26).");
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
