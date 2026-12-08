using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>One LightBurn layer: its settings, and the outlines of every shape on it.</summary>
public sealed class LbrnLayer
{
    /// <summary>The layer number shapes refer to (CutIndex).</summary>
    public int Index { get; init; }

    public string Name { get; init; } = "";

    /// <summary>As stored in the file: Cut (Line), Scan (Fill), Offset (Offset Fill), Image, Tool.</summary>
    public string Mode { get; init; } = "Cut";

    /// <summary>Max Power, percent.</summary>
    public double Power { get; init; }

    /// <summary>
    /// The speed LightBurn stores: always millimetres per second, whatever units its
    /// window shows (mm/min, inches).
    /// </summary>
    public double Speed { get; init; }

    public int Passes { get; init; } = 1;

    /// <summary>Position in LightBurn's layer list. Lower runs first.</summary>
    public int Priority { get; init; }

    /// <summary>The layer's Output switch.</summary>
    public bool Output { get; init; } = true;

    /// <summary>Outlines in workspace millimetres, curves already flattened.</summary>
    public List<Subpath> Paths { get; } = [];
}
