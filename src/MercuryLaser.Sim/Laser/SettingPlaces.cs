using MercuryLaser.Machine;

namespace MercuryLaser.Sim.Laser;

/// <summary>
/// The laser's 16 places for a speed and a power. A job's VS / FS pairs fill them in a ring:
/// each pair goes in the next place, and the next job carries on from where the last one
/// stopped (docs/job-format.md, section 3). Never changes; every change makes a new one.
/// </summary>
public sealed class SettingPlaces
{
    private readonly PenSetting[] _places;
    private readonly bool[] _keptPower;
    private readonly int _next;

    private SettingPlaces(PenSetting[] places, bool[] keptPower, int next)
    {
        _places = places;
        _keptPower = keptPower;
        _next = next;
    }

    /// <summary>
    /// As the laser comes on: filling starts at place 1. What the places hold then is not known;
    /// zero power is assumed.
    /// </summary>
    public static SettingPlaces AtPowerOn { get; } = new(
        [.. Enumerable.Repeat(PenSetting.Unused, MercuryMachine.Pens)], new bool[MercuryMachine.Pens], 0);

    /// <summary>The place the next pair goes in, 1 to 16. Anything but 1 between jobs means later jobs come out wrong.</summary>
    public int NextPlace => _next + 1;

    /// <summary>What a pen really burns with.</summary>
    public PenSetting this[int pen] => _places[pen - 1];

    /// <summary>True when the last pair for this pen asked for power 0 and the old power stayed.</summary>
    public bool KeptPower(int pen) => _keptPower[pen - 1];

    /// <summary>These places after one more pair.</summary>
    /// <param name="zeroKeepsPower">Whether FS0 leaves the place's old power as it was (<see cref="LaserBeliefs.ZeroPowerKeepsLast"/>).</param>
    public SettingPlaces With(PenSetting pair, bool zeroKeepsPower)
    {
        PenSetting[] places = [.. _places];
        bool[] kept = [.. _keptPower];
        int old = places[_next].PowerPercent;
        bool keeps = zeroKeepsPower && pair.PowerPercent == 0 && old > 0;
        places[_next] = keeps ? pair with { PowerPercent = old } : pair;
        kept[_next] = keeps;
        return new SettingPlaces(places, kept, (_next + 1) % MercuryMachine.Pens);
    }

    /// <summary>These places with a panel change over them.</summary>
    /// <param name="onlyPen">The one pen it counts for, or null for all of them.</param>
    public SettingPlaces With(PanelChange change, int? onlyPen)
    {
        PenSetting[] places = [.. _places];
        bool[] kept = [.. _keptPower];
        for (int i = 0; i < places.Length; i++)
        {
            if (onlyPen is int pen && pen != i + 1) continue;
            places[i] = new PenSetting(change.SpeedTenths ?? places[i].SpeedTenths, change.PowerPercent ?? places[i].PowerPercent);
            if (change.PowerPercent is not null) kept[i] = false;
        }
        return new SettingPlaces(places, kept, _next);
    }

    /// <summary>The same settings, filling from place 1 again.</summary>
    public SettingPlaces FromTheStart() => new(_places, _keptPower, 0);
}
