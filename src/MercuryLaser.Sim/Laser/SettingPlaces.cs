using MercuryLaser.Machine;

namespace MercuryLaser.Sim.Laser;

/// <summary>
/// The laser's 16 places for a speed and a power. A job's VS / FS pairs fill them in a ring:
/// each goes in the next place, and the next job carries on from where the last one
/// stopped (docs/job-format.md, section 3). Speeds and powers each have their own ring, as in firmware 2.28. Never changes; every change makes a new one.
/// </summary>
public sealed class SettingPlaces
{
    private readonly PenSetting[] _places;
    private readonly bool[] _keptPower;
    private readonly int _nextSpeed;
    private readonly int _nextPower;

    private SettingPlaces(PenSetting[] places, bool[] keptPower, int nextSpeed, int nextPower)
    {
        _places = places;
        _keptPower = keptPower;
        _nextSpeed = nextSpeed;
        _nextPower = nextPower;
    }

    /// <summary>
    /// As the laser comes on: filling starts at place 1. They hold zeros then in
    /// firmware 2.28.
    /// </summary>
    public static SettingPlaces AtPowerOn { get; } = new(
        [.. Enumerable.Repeat(PenSetting.Unused, MercuryMachine.Pens)], new bool[MercuryMachine.Pens], 0, 0);

    /// <summary>These settings in places 1 to 16, for a job that uses the panel's setups.</summary>
    public static SettingPlaces Of(IReadOnlyList<PenSetting> settings) => new([.. settings], new bool[MercuryMachine.Pens], 0, 0);

    /// <summary>The place the next speed goes in, 1 to 16. Anything but 1 between jobs means later jobs come out wrong.</summary>
    public int NextSpeedPlace => _nextSpeed + 1;

    /// <summary>The same for the next power.</summary>
    public int NextPowerPlace => _nextPower + 1;

    /// <summary>What a pen really burns with.</summary>
    public PenSetting this[int pen] => _places[pen - 1];

    /// <summary>True when the last pair for this pen asked for power 0 and the old power stayed.</summary>
    public bool KeptPower(int pen) => _keptPower[pen - 1];

    /// <summary>These places after one more speed.</summary>
    public SettingPlaces WithSpeed(int tenths)
    {
        PenSetting[] places = [.. _places];
        places[_nextSpeed] = places[_nextSpeed] with { SpeedTenths = tenths };
        return new SettingPlaces(places, _keptPower, (_nextSpeed + 1) % MercuryMachine.Pens, _nextPower);
    }

    /// <summary>These places after one more power.</summary>
    /// <param name="zeroKeepsPower">Whether FS0 leaves the place's old power as it was (<see cref="LaserBeliefs.ZeroPowerKeepsLast"/>).</param>
    public SettingPlaces WithPower(int percent, bool zeroKeepsPower)
    {
        PenSetting[] places = [.. _places];
        bool[] kept = [.. _keptPower];
        bool keeps = zeroKeepsPower && percent == 0 && places[_nextPower].PowerPercent > 0;
        if (!keeps) places[_nextPower] = places[_nextPower] with { PowerPercent = percent };
        kept[_nextPower] = keeps;
        return new SettingPlaces(places, kept, _nextSpeed, (_nextPower + 1) % MercuryMachine.Pens);
    }

    /// <summary>These places with one pen at another speed. No ring moves on.</summary>
    public SettingPlaces WithPenAt(int pen, int speedTenths)
    {
        if (this[pen].SpeedTenths == speedTenths) return this;
        PenSetting[] places = [.. _places];
        places[pen - 1] = places[pen - 1] with { SpeedTenths = speedTenths };
        return new SettingPlaces(places, _keptPower, _nextSpeed, _nextPower);
    }

    /// <summary>These places with one pen's setting changed on the panel. No ring moves on.</summary>
    public SettingPlaces WithPenAt(int pen, PenSetting setting)
    {
        PenSetting[] places = [.. _places];
        bool[] kept = [.. _keptPower];
        kept[pen - 1] = kept[pen - 1] && places[pen - 1].PowerPercent == setting.PowerPercent;
        places[pen - 1] = setting;
        return new SettingPlaces(places, kept, _nextSpeed, _nextPower);
    }

    /// <summary>The same settings, filling from place 1 again.</summary>
    public SettingPlaces FromTheStart() => new(_places, _keptPower, 0, 0);
}
