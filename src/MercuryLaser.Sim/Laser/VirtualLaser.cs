using MercuryLaser.Geometry;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Burning;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Sim.Laser;

/// <summary>
/// The simulated laser: its memory, its panel buttons, its head and what is on its table. It
/// only moves when <see cref="Advance"/> is called, so the window decides how fast time goes and
/// tests need no waiting. For one thread at a time.
/// </summary>
public sealed class VirtualLaser
{
    /// <summary>What firmware 2.28 leaves for jobs on a machine with 16 MB.</summary>
    public const int MemoryBytes = 16_162_816;

    /// <summary>The most jobs in memory, from the manual.</summary>
    public const int MostJobs = 100;

    /// <summary>How far one press of an arrow, UP or DOWN moves things here. The real ones move for as long as they are held.</summary>
    private const double PressMm = 1;

    /// <summary>How far the table goes down by itself after switching on (the manual).</summary>
    private const double TableDownMm = 50;

    private static readonly string[] StartUp = ["  LaserPro MERCURY", "  Firmware V1.42", "  Copyright  2001", ""];

    private readonly List<HeldJob> _jobs = [];
    private readonly List<byte[]> _outside = [];                        // single file mode: jobs the print server still holds
    private readonly Dictionary<HeldJob, double> _ranFor = [];
    private readonly PenSetting[] _setups = [.. Enumerable.Repeat(new PenSetting(500, 50), MercuryMachine.Pens)];
    private byte[] _unfinished = [];                                    // a job whose end has not come
    private int _step;                  // the move under way, in the run
    private int _editValue;
    private PenSetting? _setInPause;    // what the pen at work was changed to in this pause, as shown
    private LaserBeliefs _runBeliefs = new();

    /// <summary>Something happened that belongs in the log.</summary>
    public event Action<RunNote>? Noted;

    public LaserState State { get; private set; } = LaserState.Ready;

    /// <summary>What to believe where nobody is sure. A change counts from the next Start.</summary>
    public LaserBeliefs Beliefs { get; set; } = new();

    public BurnMap Material { get; } = new();

    /// <summary>The jobs in memory, oldest first.</summary>
    public IReadOnlyList<HeldJob> Jobs => _jobs;

    /// <summary>The job Start will run, or -1 when there is none.</summary>
    public int Selected { get; private set; } = -1;

    /// <summary>The job under way, or null.</summary>
    public JobRun? Run { get; private set; }

    /// <summary>How long the job has been running, in the laser's own time.</summary>
    public double Seconds { get; private set; }

    public Point2 Head { get; private set; } = JobInterpreter.Home;

    public SettingPlaces Places { get; private set; } = SettingPlaces.AtPowerOn;

    /// <summary>The move under way, or null when the head is still.</summary>
    public MotionStep? Current => Run is not null && _step < Run.Steps.Count ? Run.Steps[_step] : null;

    /// <summary>What is on the table. It decides which lines count as cuts.</summary>
    public SheetMaterial Sheet { get; set; } = SheetMaterial.BalticBirch3Mm;

    /// <summary>The FUNCTION menu and what was chosen in it.</summary>
    public PanelMenu Menu { get; } = new();

    /// <summary>The 16 setups kept in the panel, for jobs that do not come from GCC's driver or from us. 50% and 50% from the factory.</summary>
    public IReadOnlyList<PenSetting> Setups => _setups;

    /// <summary>Words on the screen that the next key takes away, or null.</summary>
    public IReadOnlyList<string>? Message { get; private set; } = StartUp;

    /// <summary>The value the arrows are changing, after SPEED or POWER and before ENTER or ESC.</summary>
    public PanelField? Editing { get; private set; }

    /// <summary>True after one press of DEL FILE.</summary>
    public bool ConfirmingDelete { get; private set; }

    /// <summary>True between PAUSE and RESUME.</summary>
    public bool Paused { get; private set; }

    /// <summary>True from the end of a job until another key or job changes the screen.</summary>
    public bool ShowsStop { get; private set; }

    /// <summary>The pointer that shows where the laser will burn.</summary>
    public bool RedBeam { get; private set; }

    /// <summary>How far the table is below focus, in millimetres. Below zero: above it.</summary>
    public double TableMm { get; private set; } = TableDownMm;

    /// <summary>Whether AUTO FOCUS has been used since switching on.</summary>
    public bool Focused { get; private set; }

    /// <summary>Memory left for jobs, in bytes.</summary>
    public int FreeBytes => MemoryBytes - _unfinished.Length - _jobs.Sum(job => job.Bytes.Length);

    /// <summary>How long a job took when it last ran, in seconds, or null.</summary>
    public double? RanFor(HeldJob job) => _ranFor.TryGetValue(job, out double seconds) ? seconds : null;

    /// <summary>True while the beam is burning.</summary>
    public bool BeamOn => !Paused && Current is { Kind: not MotionKind.Travel, PowerPercent: > 0 };

    // ---- jobs coming in ----

    /// <summary>A job comes in from the print server. In multiple file mode it waits for Start.</summary>
    public void Receive(byte[] job)
    {
        string name = JobInterpreter.NameOf(job);
        if (State == LaserState.Off)
        {
            Say(RunNoteKind.Guess, $"\"{name}\" arrived while the laser is off, so it is lost. What the real print server does then is not known.");
            return;
        }
        Say(RunNoteKind.Info, $"\"{name}\" arrived: {job.Length:N0} bytes.");
        if (Menu.SingleFile)
        {
            _outside.Add(job);
            if (State == LaserState.Listening) RunNextOutside();
            else Say(RunNoteKind.Info, "Single file mode: the laser takes it when it is started and has nothing else to do.");
            return;
        }

        byte[] whole = [.. _unfinished, .. job];
        _unfinished = [];
        if (!whole.AsSpan().EndsWith(";PG;"u8))
        {
            _unfinished = whole;
            Say(RunNoteKind.Problem, $"\"{name}\" does not end with \";PG;\", so the laser goes on waiting for the rest and does not list it. " +
                                     "The next job will be stuck to the end of it (firmware 2.28).");
            return;
        }
        if (whole.Length > job.Length) Say(RunNoteKind.Problem, "It was stuck to the end of the unfinished job before it. The two are now one job.");
        if (_jobs.Count == MostJobs)
        {
            Message = ["More than 100 files", "are not allowed", "Please delete some", "and send again"];
            Say(RunNoteKind.Problem, "The laser already holds 100 jobs, so this one is lost.");
            return;
        }
        if (whole.Length > FreeBytes)
        {
            Message = ["Not a complete file", "due to out of memory", "Please delete files", "then other files"];
            Say(RunNoteKind.Problem, $"There is no room for it: {FreeBytes:N0} bytes are free. In single file mode a job of any size runs.");
            return;
        }
        _jobs.Add(new HeldJob(JobInterpreter.NameOf(whole), whole));
        if (State != LaserState.Running && (Beliefs.NewJobIsSelected || Selected < 0))
        {
            CloseScreens();
            Selected = _jobs.Count - 1;
        }
    }

    /// <summary>Single file mode: the print server hands over the next job, and it runs at once.</summary>
    private void RunNextOutside()
    {
        if (_outside.Count == 0) return;
        _jobs.Clear();
        _jobs.Add(new HeldJob(JobInterpreter.NameOf(_outside[0]), _outside[0]));
        _outside.RemoveAt(0);
        Selected = 0;
        StartRun();
    }

    // ---- the panel: running a job ----

    /// <summary>START/STOP, which is one key on the real panel.</summary>
    public void PressStartStop()
    {
        if (State is LaserState.Running or LaserState.Listening) PressStop();
        else PressStart();
    }

    /// <summary>
    /// What START/STOP does when stopped: runs the selected job from its first byte. In single
    /// file mode it runs whatever arrives, from now on.
    /// </summary>
    public void PressStart()
    {
        if (State != LaserState.Ready) return;
        CloseScreens();
        if (Menu.SingleFile)
        {
            State = LaserState.Listening;
            RunNextOutside();
            return;
        }
        if (Selected < 0)
        {
            Message = ["Wait until at least", "one complete file is", "received,then press", "START to start a job"];
            return;
        }
        StartRun();
    }

    private void StartRun()
    {
        HeldJob job = _jobs[Selected];
        CloseScreens();
        _runBeliefs = Beliefs;
        Run = JobInterpreter.Read(job.Bytes, Places, Head, _runBeliefs, _setups);
        _step = 0;
        _setInPause = null;
        Seconds = 0;
        State = LaserState.Running;
        Say(RunNoteKind.Info, $"Started \"{Run.Name}\": {Run.Steps.Count:N0} moves, about {Clock(Run.Seconds)} (an estimate; the laser has not been timed).");
        foreach (RunNote note in Run.Notes) Noted?.Invoke(note);
        SayWhatCuts(Run);
        if (Run.Steps.Count == 0) EndRun("had nothing to do", stopped: false);
    }

    /// <summary>What START/STOP does during a job: ends it. It cannot carry on. The next Start runs it from the beginning.</summary>
    public void PressStop()
    {
        if (State == LaserState.Listening) State = LaserState.Ready;
        if (State != LaserState.Running) return;
        // The laser reads far ahead, so all of a normal job's settings are already in.
        Places = Run!.PlacesAtEnd;
        EndRun("stopped", stopped: true);
    }

    /// <summary>PAUSE: the beam goes off and the head waits where it is, even partway along a line.</summary>
    public void PressPause()
    {
        if (State == LaserState.Running) Paused = true;
    }

    /// <summary>RESUME. Not while a number is being changed. Held while switching on, the real one starts the firmware loader instead; that is not simulated.</summary>
    public void PressResume()
    {
        if (Editing is not null) return;
        Paused = false;
        _setInPause = null;
    }

    // ---- the panel: jobs in memory ----

    /// <summary>NEXT FILE. There is no key for the one before: after the last comes the first. Only while stopped, and not in single file mode.</summary>
    public void PressNextFile()
    {
        if (State != LaserState.Ready || Menu.SingleFile) return;
        CloseScreens();
        if (_jobs.Count > 0) Selected = (Selected + 1) % _jobs.Count;
    }

    /// <summary>DEL FILE: asks the first time, and the second press takes the selected job out of memory.</summary>
    public void PressDelete()
    {
        if (State != LaserState.Ready || Menu.SingleFile || Selected < 0) return;
        bool sure = ConfirmingDelete;
        CloseScreens();
        ConfirmingDelete = !sure;
        if (!sure) return;
        Say(RunNoteKind.Info, $"\"{_jobs[Selected].Name}\" deleted.");
        _ranFor.Remove(_jobs[Selected]);
        _jobs.RemoveAt(Selected);
        Selected = Math.Min(Selected, _jobs.Count - 1);
    }

    private void ClearMemory()
    {
        _jobs.Clear();
        _ranFor.Clear();
        _unfinished = [];
        Selected = -1;
    }

    // ---- the panel: speed and power ----

    /// <summary>
    /// SPEED or POWER; the arrows then change it. During a pause it is the setting of the pen at
    /// work. While stopped it is one of the panel's own setups, which jobs like ours never use.
    /// </summary>
    public void PressChange(PanelField field)
    {
        if (State != LaserState.Ready && !Paused) return;
        CloseScreens();
        Editing = field;
        _editValue = field == PanelField.Speed ? SettingAtHand.SpeedTenths : SettingAtHand.PowerPercent;
    }

    /// <summary>The setting that SPEED and POWER would change now.</summary>
    private PenSetting SettingAtHand => Paused && Current is MotionStep step ? _setInPause ?? step.Places[step.Pen] : _setups[Menu.Setup - 1];

    /// <summary>The setting being changed, with the change in it.</summary>
    public PenSetting EditedSetting => Editing switch
    {
        PanelField.Speed => SettingAtHand with { SpeedTenths = _editValue },
        PanelField.Power => SettingAtHand with { PowerPercent = _editValue },
        _ => SettingAtHand,
    };

    /// <summary>The up (1) and down (-1) arrows: a number, a choice in the menu, or the head toward the back or front.</summary>
    public void PressArrow(int direction)
    {
        if (Menu.Item is not null) Menu.Change(direction);
        else if (Editing == PanelField.Speed) _editValue = Math.Clamp(_editValue + direction * SpeedStep(direction), 1, 1000);
        else if (Editing == PanelField.Power) _editValue = Math.Clamp(_editValue + direction, 1, 100);
        else MoveHead(0, -direction * PressMm);
    }

    /// <summary>Tenths of a percent below 3%, whole percents above.</summary>
    private int SpeedStep(int direction) => _editValue < 30 || (_editValue == 30 && direction < 0) ? 1 : 10;

    /// <summary>The right arrow: moves the head.</summary>
    public void PressRight() => MoveHead(PressMm, 0);

    /// <summary>ESC leaves whatever is open. With nothing open it is the left arrow, and moves the head.</summary>
    public void PressEscape()
    {
        if (Menu.Item is null && Editing is null && !ConfirmingDelete && Message is null) MoveHead(-PressMm, 0);
        else CloseScreens();
    }

    /// <summary>ENTER keeps a number or a choice.</summary>
    public void PressEnter()
    {
        if (Menu.Item is not null)
        {
            if (Menu.Enter() is MenuItem settled) Settle(settled);
            return;
        }
        if (Editing is not PanelField field) return;
        PenSetting setting = EditedSetting;
        Editing = null;
        string words = $"speed {setting.SpeedTenths / 10.0:0.0}%, power {setting.PowerPercent}%";
        if (!Paused)
        {
            _setups[Menu.Setup - 1] = setting;
            Say(RunNoteKind.Info, $"The panel's setup {Menu.Setup} is now {words}. Jobs from GCC's driver and from Laser Send bring their own settings and do not use it.");
            return;
        }
        if (Current is not MotionStep step) return;
        _setInPause = setting;
        int burns = _runBeliefs.PausedPowerDoubles ? Math.Min(100, 2 * setting.PowerPercent) : setting.PowerPercent;
        ChangePen(step.Pen, old => field == PanelField.Speed ? old with { SpeedTenths = setting.SpeedTenths } : old with { PowerPercent = burns });
        Say(RunNoteKind.Info, $"Pen {step.Pen} goes on with {words}. The other pens, and the next job, keep their own.");
        if (field == PanelField.Power)
        {
            Say(RunNoteKind.Guess, _runBeliefs.PausedPowerDoubles
                ? $"Here it burns at twice that, {burns}%, as firmware 2.28 would."
                : "Firmware 2.28 would burn at twice that. Whether dad's does is not known.");
        }
    }

    /// <summary>The rest of the job with another setting for one pen, from the next move on. The laser has a few moves worked out already, which keep the old one; that is left out.</summary>
    private void ChangePen(int pen, Func<PenSetting, PenSetting> change)
    {
        List<MotionStep> steps = [.. Run!.Steps.Take(_step + 1)];
        IEnumerable<MotionStep> rest = Run.Steps.Skip(_step + 1)
            .Select(step => step.Pen == pen ? step with { Places = step.Places.WithPenAt(pen, change(step.Places[pen])) } : step);
        steps.AddRange(MotionPlanner.Schedule(rest, steps[^1].EndSeconds));
        Run = Run with { Steps = steps, PlacesAtEnd = Run.PlacesAtEnd.WithPenAt(pen, change(Run.PlacesAtEnd[pen])) };
    }

    // ---- the panel: setting up ----

    /// <summary>FUNCTION: opens the menu, and steps through it. Only while stopped.</summary>
    public void PressFunction()
    {
        if (State != LaserState.Ready) return;
        MenuItem? at = Menu.Item;
        if (at is null) CloseScreens();
        Menu.Next();
    }

    /// <summary>Does what a menu item stands for, once it is settled.</summary>
    private void Settle(MenuItem item)
    {
        switch (item)
        {
            case MenuItem.MemoryBuffer:
                if (_jobs.Count > 0) Say(RunNoteKind.Guess, "The jobs in memory are cleared. That a change of memory mode does this is assumed.");
                ClearMemory();
                Say(RunNoteKind.Info, Menu.SingleFile
                    ? "Single file mode. After START, every job runs as soon as it arrives."
                    : "Multiple file mode. Jobs wait in memory for START.");
                break;
            case MenuItem.TablePosition:
                TableMm = Focused ? 0 : TableDownMm;
                break;
            case MenuItem.DeleteAll:
                if (!Menu.SingleFile) ClearMemory();
                break;
            case MenuItem.TuneFocus:
                Menu.Close();
                Message = Focused
                    ? ["Press arrow UP/DOWN", "key to tune focusing", "position then press", "ENTER"]
                    : ["Press AUTO FOCUS key", "then FUNCTION key", "select the function", "Tune (Autofocusing)"];
                break;
            case MenuItem.PowerRamp:
                Say(RunNoteKind.Info, $"Power ramp: {Menu.Chosen(item)}. A job's own RS setting goes before this one, and our jobs always send it.");
                break;
        }
    }

    /// <summary>AUTO FOCUS: the table comes up until the work touches the focus tool, and stops in focus.</summary>
    public void PressAutoFocus()
    {
        if (State != LaserState.Ready) return;
        CloseScreens();
        TableMm = 0;
        Focused = true;
        ShowTable();
    }

    /// <summary>The UP (1) and DOWN (-1) keys beside AUTO FOCUS: the table, not the head.</summary>
    public void PressTable(int direction)
    {
        if (State != LaserState.Ready) return;
        CloseScreens();
        TableMm -= direction * PressMm;
        ShowTable();
    }

    private void ShowTable() =>
        Message = ["Focusing", "Then do setup or", "send a file", Menu.Inches ? $"{TableMm / 25.4,15:0.00} inch" : $"{TableMm,17:0.0} mm"];

    /// <summary>RED BEAM: the pointer on or off.</summary>
    public void PressRedBeam()
    {
        if (State is LaserState.Ready or LaserState.Listening) RedBeam = !RedBeam;
    }

    private void MoveHead(double x, double y)
    {
        if (State != LaserState.Ready) return;
        CloseScreens();
        Head = new Point2(Math.Clamp(Head.X + x, JobInterpreter.Home.X, MercuryMachine.TableXmm), Math.Clamp(Head.Y + y, 0, MercuryMachine.TableYmm));
        double unit = Menu.Inches ? 25.4 : 1;
        Message = ["STOP;Move:", "Do setup or send", "files, NEXT FILE", $"X:{Head.X / unit,6:0.0}  Y:{Head.Y / unit,6:0.0}"];
    }

    /// <summary>Back to the plain screen, dropping whatever was not entered.</summary>
    private void CloseScreens()
    {
        Menu.Close();
        Editing = null;
        ConfirmingDelete = false;
        Message = null;
        ShowsStop = false;
    }

    /// <summary>The speed and power on the screen for the selected job. Firmware 2.28 shows the first ones in the job, which are pen 1's.</summary>
    public PenSetting OnScreen
    {
        get
        {
            if (Selected < 0) return PenSetting.Unused;
            JobHeader header = _jobs[Selected].Header;
            return header[Beliefs.ScreenShowsFirstPenUsed ? header.FirstPen : 1] ?? _setups[Menu.Setup - 1];
        }
    }

    /// <summary>
    /// The power switch. Off and on clears the setting places, as seen after the runs of 2026-12-19, and
    /// empties the memory. Switching on is the only time the head goes home by itself.
    /// </summary>
    public void SwitchPower()
    {
        if (State != LaserState.Off)
        {
            Run = null;
            Paused = false;
            RedBeam = false;
            ClearMemory();
            CloseScreens();
            State = LaserState.Off;
            Say(RunNoteKind.Info, "The laser is off.");
            return;
        }
        Places = SettingPlaces.AtPowerOn;
        Head = JobInterpreter.Home;
        TableMm = TableDownMm;
        Focused = false;
        Message = StartUp;
        State = Menu.SingleFile ? LaserState.Listening : LaserState.Ready;
        Say(RunNoteKind.Info, "The laser is on. The head went home and the table went down, so focus again.");
        if (State == LaserState.Listening) RunNextOutside();
    }

    // ---- time ----

    /// <summary>Lets this much of the laser's time go by.</summary>
    public void Advance(double seconds)
    {
        if (State != LaserState.Running || Paused || seconds <= 0) return;
        double before = Seconds;
        Seconds += seconds;
        while (Current is MotionStep step)
        {
            double from = step.DistanceAt(before), to = step.DistanceAt(Seconds);
            Material.Burn(step, from, to, _runBeliefs);
            Head = step.PointAt(to);
            if (Seconds < step.EndSeconds) return;
            _step++;
        }
        Seconds = Run!.Seconds;
        Places = Run.PlacesAtEnd;
        Head = Run.End;
        EndRun("finished", stopped: false);
    }

    /// <summary>Runs the rest of the job at once.</summary>
    public void FinishNow()
    {
        Paused = false;
        Advance(Run is null ? 0 : Run.Seconds - Seconds + 1);
    }

    /// <summary>A time as minutes and seconds, or hours when it is that long.</summary>
    public static string Clock(double seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(Math.Round(seconds));
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time:mm\\:ss}" : $"{time.Minutes}:{time:ss}";
    }

    /// <summary>One line in the log on which of the job's lines go through the sheet.</summary>
    private void SayWhatCuts(JobRun run)
    {
        if (!Sheet.IsJudged) return;
        List<(CutVerdict Verdict, string Text)> pens = run.Steps.Where(step => step.Kind == MotionKind.Cut)
            .Select(step => (step.Pen, step.PowerPercent, step.SpeedPercent)).Distinct()
            .Select(line => (Sheet.Judge(line.PowerPercent / line.SpeedPercent, line.PowerPercent / line.SpeedPercent),
                $"pen {line.Pen} (power {line.PowerPercent}, speed {line.SpeedPercent:0.0})")).ToList();
        if (pens.Count == 0) return;

        List<string> parts = [];
        foreach ((CutVerdict verdict, string words) in new[]
                 {
                     (CutVerdict.CutsThrough, "cuts through"), (CutVerdict.NotSure, "not sure"), (CutVerdict.MarksOnly, "only marks"),
                 })
        {
            List<string> these = pens.Where(pen => pen.Verdict == verdict).Select(pen => pen.Text).ToList();
            if (these.Count > 0) parts.Add($"{words}: {string.Join(", ", these)}");
        }
        bool sure = pens.All(pen => pen.Verdict != CutVerdict.NotSure);
        Say(sure ? RunNoteKind.Info : RunNoteKind.Guess, $"Lines on {Sheet.Name}, one pass: {string.Join("; ", parts)}. {Sheet.Evidence}");
    }

    private void EndRun(string how, bool stopped)
    {
        string name = Run!.Name;
        if (Run.Steps.Count == 0) Places = Run.PlacesAtEnd;
        CloseScreens();
        Run = null;
        Paused = false;
        State = LaserState.Ready;
        ShowsStop = true;
        _ranFor[_jobs[Selected]] = Seconds;
        Say(RunNoteKind.Info, $"\"{name}\" {how} after {Clock(Seconds)}.{(Menu.EofAlarm && !stopped ? " (Beep.)" : "")}");
        if (!Menu.SingleFile) return;
        ClearMemory();                                                  // a job in single file mode is not kept
        if (stopped) return;
        State = LaserState.Listening;
        RunNextOutside();
    }

    private void Say(RunNoteKind kind, string text) => Noted?.Invoke(new RunNote(kind, text));
}
