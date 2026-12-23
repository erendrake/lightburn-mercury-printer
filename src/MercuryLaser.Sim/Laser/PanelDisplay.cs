using MercuryLaser.Machine;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Sim.Laser;

/// <summary>
/// What the panel's screen says. The start-up text and the screen for a waiting job are the
/// real ones, letter for letter from photos of dad's panel (2026-12-23). The screens while a
/// job runs, and while a value is being changed, are ours: nobody has photographed those.
/// </summary>
public static class PanelDisplay
{
    public const int Lines = 4;

    /// <summary>The screen's width in letters, counted from the photo.</summary>
    public const int Width = 20;

    /// <summary>Room for a job's name. A name of ten letters filled it; that a longer one is cut off is likely.</summary>
    public const int NameWidth = 10;

    private static readonly string[] StartUp = ["  LaserPro MERCURY", "  Firmware V1.42", "  Copyright  2001", ""];

    /// <summary>Always <see cref="Lines"/> lines, none longer than <see cref="Width"/>.</summary>
    public static IReadOnlyList<string> Read(VirtualLaser laser)
    {
        string[] lines = laser.State switch
        {
            LaserState.Off => ["", "", "", ""],
            LaserState.Running => Running(laser),
            // What the real one shows with an empty memory is not known.
            _ when laser.Selected < 0 => StartUp,
            _ => Waiting(laser),
        };
        return [.. lines.Select(line => line.Length > Width ? line[..Width] : line)];
    }

    private static string[] Waiting(VirtualLaser laser)
    {
        HeldJob job = laser.Jobs[laser.Selected];
        string name = job.Name.Length > NameWidth ? job.Name[..NameWidth] : job.Name;
        PenSetting shown = laser.OnScreen;
        return
        [
            $"File:#{laser.Selected + 1,3} {name}",
            Speed(shown.SpeedTenths / 10.0),
            $"Power:{shown.PowerPercent,4}% PPI:{job.Header.Ppi,4}",
            laser.Editing is null ? $"DPI:{job.Header.Dpi,5} Copies{0,4}" : "ENTER keeps, ESC no",
        ];
    }

    private static string[] Running(VirtualLaser laser)
    {
        MotionStep? step = laser.Current;
        string doing = step?.Kind switch
        {
            _ when laser.Paused => "PAUSED",
            MotionKind.Engrave => "ENGRAVING",
            MotionKind.Cut => "CUTTING",
            _ => "MOVING",
        };
        double left = laser.Run!.Seconds - laser.Seconds;
        return
        [
            step is null ? doing : $"{doing,-10} PEN {step.Pen}",
            step is null ? "" : Speed(step.SpeedPercent),
            step is null ? "" : $"Power:{step.PowerPercent,4}%",
            $"{VirtualLaser.Clock(laser.Seconds)} LEFT {VirtualLaser.Clock(left)}",
        ];
    }

    private static string Speed(double percent) => $"Speed:{percent,5:0.0}%";
}
