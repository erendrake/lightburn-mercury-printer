using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Sim.Laser;

/// <summary>
/// What the panel's screen says. From the real one we know only that it lists jobs by name and
/// shows a speed as "10.0%". The layout and the other words are ours.
/// </summary>
public static class PanelDisplay
{
    public const int Lines = 4;

    /// <summary>The screen's width in letters. The real width is not known (experiment 21).</summary>
    public const int Width = 24;

    /// <summary>Always <see cref="Lines"/> lines, none longer than <see cref="Width"/>.</summary>
    public static IReadOnlyList<string> Read(VirtualLaser laser)
    {
        List<string> lines = laser.State switch
        {
            LaserState.Off => [],
            LaserState.Running => Running(laser),
            _ when laser.Selected < 0 => ["LaserPro Mercury", "READY", "No jobs"],
            _ => [$"JOB {laser.Selected + 1} OF {laser.Jobs.Count}", laser.Jobs[laser.Selected].Name, "", "READY - press Start"],
        };
        while (lines.Count < Lines) lines.Add("");
        return lines.Select(line => line.Length > Width ? line[..Width] : line).ToList();
    }

    private static List<string> Running(VirtualLaser laser)
    {
        MotionStep? step = laser.Current;
        string doing = step?.Kind switch
        {
            MotionKind.Engrave => "ENGRAVING",
            MotionKind.Cut => "CUTTING",
            _ => "MOVING",
        };
        double left = laser.Run!.Seconds - laser.Seconds;
        return
        [
            laser.Run.Name,
            step is null ? doing : $"{doing,-10} PEN {step.Pen}",
            step is null ? "" : $"SPEED {step.SpeedPercent:0.0}%  POWER {step.PowerPercent}%",
            $"{VirtualLaser.Clock(laser.Seconds)}   LEFT {VirtualLaser.Clock(left)}",
        ];
    }
}
