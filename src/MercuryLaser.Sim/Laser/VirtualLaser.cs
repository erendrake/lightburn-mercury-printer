using MercuryLaser.Geometry;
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
        if (State != LaserState.Running) Selected = _jobs.Count - 1;
        Say(RunNoteKind.Info, $"\"{name}\" arrived: {job.Length:N0} bytes.");
    }

    // ---- the panel ----

    /// <summary>Runs the selected job.</summary>
    public void PressStart()
    {
        if (State != LaserState.Ready || Selected < 0) return;
        HeldJob job = _jobs[Selected];
        _runBeliefs = Beliefs;
        Run = JobInterpreter.Read(job.Bytes, Places, Head, _runBeliefs);
        _step = 0;
        Seconds = 0;
        State = LaserState.Running;
        Say(RunNoteKind.Info, $"Started \"{Run.Name}\": {Run.Steps.Count:N0} moves, about {Clock(Run.Seconds)} (an estimate; the laser has not been timed).");
        foreach (RunNote note in Run.Notes) Noted?.Invoke(note);
        if (Run.Steps.Count == 0) EndRun("had nothing to do");
    }

    /// <summary>Ends the job where it is. The job stays in memory. Whether the real one can carry on after Stop is not known.</summary>
    public void PressStop()
    {
        if (State != LaserState.Running) return;
        if (Current is MotionStep step) Places = step.Places;
        EndRun("stopped");
    }

    /// <summary>Selects an earlier (-1) or later (1) job.</summary>
    public void PressArrow(int direction)
    {
        if (State == LaserState.Ready && _jobs.Count > 0) Selected = Math.Clamp(Selected + direction, 0, _jobs.Count - 1);
    }

    /// <summary>Takes the selected job out of memory.</summary>
    public void PressDelete()
    {
        if (State != LaserState.Ready || Selected < 0) return;
        Say(RunNoteKind.Info, $"\"{_jobs[Selected].Name}\" deleted.");
        _jobs.RemoveAt(Selected);
        Selected = Math.Min(Selected, _jobs.Count - 1);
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
            _jobs.Clear();
            Selected = -1;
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
        if (State != LaserState.Running || seconds <= 0) return;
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
    public void FinishNow() => Advance(Run is null ? 0 : Run.Seconds - Seconds + 1);

    /// <summary>A time as minutes and seconds, or hours when it is that long.</summary>
    public static string Clock(double seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(Math.Round(seconds));
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time:mm\\:ss}" : $"{time.Minutes}:{time:ss}";
    }

    private void EndRun(string how)
    {
        string name = Run!.Name;
        if (Run.Steps.Count == 0) Places = Run.PlacesAtEnd;
        Run = null;
        State = LaserState.Ready;
        Say(RunNoteKind.Info, $"\"{name}\" {how} after {Clock(Seconds)}.");
    }

    private void Say(RunNoteKind kind, string text) => Noted?.Invoke(new RunNote(kind, text));
}
