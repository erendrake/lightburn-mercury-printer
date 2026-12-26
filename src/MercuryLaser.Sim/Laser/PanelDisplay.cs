using System.Globalization;
using MercuryLaser.Machine;
using MercuryLaser.Sim.Jobs;
using MercuryLaser.Sim.Motion;

namespace MercuryLaser.Sim.Laser;

/// <summary>
/// What the panel's screen says. The start-up text and the screen for a waiting job are the
/// real ones, letter for letter from photos of dad's panel (2026-12-23). The others are from the
/// manual and firmware 2.28 (docs/firmware/panel.md): nobody has photographed those.
/// </summary>
public static class PanelDisplay
{
    public const int Lines = 4;

    /// <summary>The screen's width in letters, counted from the photo.</summary>
    public const int Width = 20;

    /// <summary>Room for a job's name. A name of ten letters filled it; that a longer one is cut off is likely.</summary>
    public const int NameWidth = 10;

    /// <summary>Always <see cref="Lines"/> lines, none longer than <see cref="Width"/>.</summary>
    public static IReadOnlyList<string> Read(VirtualLaser laser)
    {
        IReadOnlyList<string> lines = laser switch
        {
            { State: LaserState.Off } => ["", "", "", ""],
            { Message: not null } => laser.Message,
            { Menu.Item: not null } => laser.Menu.Read(),
            { ConfirmingDelete: true } => ["Delete current file?", "Sure: press again", "No: ESC", ""],
            { State: LaserState.Running } => Running(laser),
            { Editing: not null } => Setup(laser),
            { State: LaserState.Listening } => ["File:", "Speed:", "Power:", "DPI:      Copies   1"],
            { Selected: < 0 } => ["Do setup or send at", "least one file then", "NEXT FILE key select", "a file then START"],
            _ => Waiting(laser),
        };
        return [.. lines.Select(line => line.Length > Width ? line[..Width] : line)];
    }

    private static string[] Waiting(VirtualLaser laser)
    {
        HeldJob job = laser.Jobs[laser.Selected];
        string name = job.Name.Length > NameWidth ? job.Name[..NameWidth] : job.Name;
        PenSetting shown = laser.OnScreen;
        // The real one loses the last digit of a speed with three: 23.4 shows as 23.0 (firmware 2.28).
        int tenths = shown.SpeedTenths is >= 100 and < 1000 ? shown.SpeedTenths / 10 * 10 : shown.SpeedTenths;
        string ran = laser.RanFor(job) is double seconds ? Clock(seconds) : "";
        return
        [
            $"File:#{laser.Selected + 1,3} {name}",
            Speed(tenths) + ran,
            laser.ShowsStop ? $"{Power(shown.PowerPercent),-16}STOP" : $"{Power(shown.PowerPercent)} PPI:{job.Header.Ppi,4}",
            laser.ShowsStop ? $"DPI:{job.Header.Dpi,5}{laser.FreeBytes / 1024,9} K" : $"DPI:{job.Header.Dpi,5} Copies{0,4}",
        ];
    }

    private static string[] Running(VirtualLaser laser)
    {
        HeldJob job = laser.Jobs[laser.Selected];
        PenSetting? shown = laser.Editing is not null ? laser.EditedSetting : laser.Current is MotionStep step ? step.Places[step.Pen] : null;
        return
        [
            $"File:#{laser.Selected + 1,3}   {Clock(laser.Seconds)}",
            $"{(shown is PenSetting speed ? Speed(speed.SpeedTenths) : ""),-15}{(laser.Editing == PanelField.Speed ? "ENTER" : "")}".TrimEnd(),
            shown is not PenSetting power ? "" : laser.Editing == PanelField.Power ? $"{Power(power.PowerPercent),-15}ENTER" : $"{Power(power.PowerPercent)} PPI:{job.Header.Ppi,4}",
            laser.Paused ? $"DPI:{job.Header.Dpi,5}      PAUSE" : $"DPI:{job.Header.Dpi,5} Copies{0,4}",
        ];
    }

    private static string[] Setup(VirtualLaser laser) =>
    [
        $"Setup # {laser.Menu.Setup}",
        laser.Editing == PanelField.Speed ? Speed(laser.EditedSetting.SpeedTenths) : Power(laser.EditedSetting.PowerPercent),
        "Ok: ENTER",
        "End operation: ESC",
    ];

    private static string Speed(int tenths) => $"Speed:{tenths / 10.0,5:0.0}%";

    private static string Power(int percent) => $"Power:{percent,4}%";

    private static string Clock(double seconds) => TimeSpan.FromSeconds(Math.Floor(seconds)).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
}
