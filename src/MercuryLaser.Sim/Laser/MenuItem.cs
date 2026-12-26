namespace MercuryLaser.Sim.Laser;

/// <summary>What the FUNCTION key steps through, in the manual's order. Later firmware adds "Set autofocusing" before the language.</summary>
public enum MenuItem
{
    MemoryBuffer,
    TablePosition,
    DeleteAll,
    Lens,
    PowerRamp,
    Unit,
    EofAlarm,
    TuneFocus,
    Setup,
    BaudRate,
    DataBits,
    Language,
}
