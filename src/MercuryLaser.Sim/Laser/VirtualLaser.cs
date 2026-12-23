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
    private readonly List<HeldJob> _jobs = [];
    private int _step;                  // the move under way, in the run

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

    /// <summary>What SPEED and POWER have changed for the selected job.</summary>
    public PanelChange Panel { get; private set; } = PanelChange.None;

    /// <summary>The value the arrows are changing, after SPEED or POWER and before ENTER or ESC.</summary>
    public PanelField? Editing { get; private set; }

    /// <summary>True between PAUSE and RESUME.</summary>
    public bool Paused { get; private set; }

    /// <summary>True while the beam is burning.</summary>
    public bool BeamOn => !Paused && Current is { Kind: not MotionKind.Travel, PowerPercent: > 0 };

    private PanelChange _beforeEditing = PanelChange.None;
    private LaserBeliefs _runBeliefs = new();

    /// <summary>A job comes in from the print server. It waits for Start.</summary>
    public void Receive(byte[] job)
    {
        string name = JobInterpreter.NameOf(job);
        if (State == LaserState.Off)
        {
            Say(RunNoteKind.Guess, $"\"{name}\" arrived while the laser is off, so it is lost. What the real print server does then is not known.");
            return;
        }
        _jobs.Add(new HeldJob(name, job));
        // Pressing Start right after sending has always run the job just sent.
        if (State != LaserState.Running) Select(_jobs.Count - 1);
        Say(RunNoteKind.Info, $"\"{name}\" arrived: {job.Length:N0} bytes.");
    }

    // ---- the panel ----

    /// <summary>START/STOP, which is one key on the real panel.</summary>
    public void PressStartStop()
    {
        if (State == LaserState.Running) PressStop();
        else PressStart();
    }

    /// <summary>What START/STOP does when nothing is running: runs the selected job.</summary>
    public void PressStart()
    {
        if (State != LaserState.Ready || Selected < 0) return;
        PressEscape();
        HeldJob job = _jobs[Selected];
        _runBeliefs = Beliefs;
        Run = JobInterpreter.Read(job.Bytes, Places, Head, _runBeliefs, Panel, _runBeliefs.PanelChangesEveryPen ? null : PenOnScreen);
        _step = 0;
        Seconds = 0;
        State = LaserState.Running;
        Say(RunNoteKind.Info, $"Started \"{Run.Name}\": {Run.Steps.Count:N0} moves, about {Clock(Run.Seconds)} (an estimate; the laser has not been timed).");
        foreach (RunNote note in Run.Notes) Noted?.Invoke(note);
        SayWhatCuts(Run);
        if (Run.Steps.Count == 0) EndRun("had nothing to do");
    }

    /// <summary>What START/STOP does during a job: ends it where it is. The job stays in memory. Whether the real one can carry on after Stop is not known.</summary>
    public void PressStop()
    {
        if (State != LaserState.Running) return;
        if (Current is MotionStep step) Places = step.Places;
        EndRun("stopped");
    }

    /// <summary>NEXT FILE. The real panel has no key for the one before, so after the last comes the first (assumed).</summary>
    public void PressNextFile()
    {
        if (State == LaserState.Ready && _jobs.Count > 0) Select((Selected + 1) % _jobs.Count);
    }

    /// <summary>PAUSE. That it holds the job where it is, with the beam off, is assumed.</summary>
    public void PressPause()
    {
        if (State == LaserState.Running) Paused = true;
    }

    /// <summary>RESUME. Held while switching on, the real one starts the firmware loader instead. That is not simulated.</summary>
    public void PressResume() => Paused = false;

    /// <summary>SPEED or POWER: the arrows then change it. How the real keys work is not known.</summary>
    public void PressChange(PanelField field)
    {
        if (State != LaserState.Ready || Selected < 0) return;
        if (Editing is null) _beforeEditing = Panel;
        Editing = field;
    }

    /// <summary>The up (1) and down (-1) arrows, by a whole percent.</summary>
    public void PressArrow(int direction)
    {
        if (Editing is null) return;
        PenSetting shown = OnScreen;
        Panel = Editing == PanelField.Speed
            ? Panel with { SpeedTenths = Math.Clamp(shown.SpeedTenths + 10 * direction, 1, 1000) }
            : Panel with { PowerPercent = Math.Clamp(shown.PowerPercent + direction, 0, 100) };
    }

    /// <summary>ENTER keeps the change.</summary>
    public void PressEnter()
    {
        if (Editing is null) return;
        Editing = null;
        PenSetting shown = OnScreen;
        if (Panel != _beforeEditing) Say(RunNoteKind.Info, $"Set on the panel: speed {shown.SpeedTenths / 10.0:0.0}%, power {shown.PowerPercent}%.");
    }

    /// <summary>ESC drops it.</summary>
    public void PressEscape()
    {
        if (Editing is null) return;
        Panel = _beforeEditing;
        Editing = null;
    }

    /// <summary>The pen whose setting the screen shows.</summary>
    private int PenOnScreen => Beliefs.ScreenShowsFirstPenUsed && Selected >= 0 ? _jobs[Selected].Header.FirstPen : 1;

    /// <summary>The speed and power on the screen for the selected job.</summary>
    public PenSetting OnScreen
    {
        get
        {
            PenSetting own = Selected < 0 ? PenSetting.Unused : _jobs[Selected].Header[PenOnScreen] ?? PenSetting.Unused;
            return new PenSetting(Panel.SpeedTenths ?? own.SpeedTenths, Panel.PowerPercent ?? own.PowerPercent);
        }
    }

    /// <summary>Puts another job on the screen.</summary>
    private void Select(int job)
    {
        PressEscape();
        if (!Beliefs.PanelChangeStays) Panel = PanelChange.None;
        Selected = job;
    }

    /// <summary>DEL FILE: takes the selected job out of memory.</summary>
    public void PressDelete()
    {
        if (State != LaserState.Ready || Selected < 0) return;
        Say(RunNoteKind.Info, $"\"{_jobs[Selected].Name}\" deleted.");
        _jobs.RemoveAt(Selected);
        Select(Math.Min(Selected, _jobs.Count - 1));
    }

    /// <summary>
    /// The power switch. Off and on clears the setting places, as seen after the runs of 2026-12-19. That it
    /// also empties the memory and sends the head home is assumed.
    /// </summary>
    public void SwitchPower()
    {
        if (State != LaserState.Off)
        {
            Run = null;
            Paused = false;
            _jobs.Clear();
            Selected = -1;
            Editing = null;
            Panel = PanelChange.None;
            State = LaserState.Off;
            Say(RunNoteKind.Info, "The laser is off.");
            return;
        }
        Places = SettingPlaces.AtPowerOn;
        Head = JobInterpreter.Home;
        State = LaserState.Ready;
        Say(RunNoteKind.Info, "The laser is on.");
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
            Material.Burn(step, from, to, _runBeliefs.GrayIsShareOfPen);
            Head = step.PointAt(to);
            if (Seconds < step.EndSeconds) return;
            _step++;
        }
        Seconds = Run!.Seconds;
        Places = Run.PlacesAtEnd;
        Head = Run.End;
        EndRun("finished");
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

    private void EndRun(string how)
    {
        string name = Run!.Name;
        if (Run.Steps.Count == 0) Places = Run.PlacesAtEnd;
        Run = null;
        Paused = false;
        State = LaserState.Ready;
        Say(RunNoteKind.Info, $"\"{name}\" {how} after {Clock(Seconds)}.");
    }

    private void Say(RunNoteKind kind, string text) => Noted?.Invoke(new RunNote(kind, text));
}
