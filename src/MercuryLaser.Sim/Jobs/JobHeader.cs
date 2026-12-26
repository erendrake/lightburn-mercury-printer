using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MercuryLaser.Machine;

namespace MercuryLaser.Sim.Jobs;

/// <summary>What the panel's screen shows about a job before it runs. Read from the front of the job only.</summary>
/// <param name="Dpi">The resolution, or 0 when the job does not say.</param>
/// <param name="Ppi">"Auto" or a number, as the job says it.</param>
/// <param name="Settings">The speed and power pairs, pen 1 first.</param>
/// <param name="FirstPen">The first pen the job selects, or 1.</param>
public sealed partial record JobHeader(int Dpi, string Ppi, IReadOnlyList<PenSetting> Settings, int FirstPen)
{
    /// <summary>Far past any header, so a long name fits. The first pen comes right after it.</summary>
    private const int FrontBytes = 4096;

    /// <summary>The setting of a pen, or null when the job has none for it.</summary>
    public PenSetting? this[int pen] => pen >= 1 && pen <= Settings.Count ? Settings[pen - 1] : null;

    public static JobHeader Of(byte[] job)
    {
        string front = Encoding.Latin1.GetString(job, 0, Math.Min(job.Length, FrontBytes));
        // The name comes first and may hold anything, so it is stepped over.
        int start = Math.Max(0, front.IndexOf("\x1bIN;", StringComparison.Ordinal));
        front = front[start..];

        Match scale = Scale().Match(front), ppi = PulsesPerInch().Match(front);
        int headerEnd = scale.Success ? scale.Index : front.Length;
        List<PenSetting> settings = [];
        foreach (Match pair in Pair().Matches(front[..headerEnd]))
            settings.Add(new PenSetting(Number(pair.Groups[1]), Number(pair.Groups[2])));
        Match pen = Select().Match(front, headerEnd);
        return new JobHeader(scale.Success ? Number(scale.Groups[1]) : 0, ppi.Success ? ppi.Groups[1].Value : "", settings,
            pen.Success ? Number(pen.Groups[1]) : 1);
    }

    private static int Number(Group digits) => int.Parse(digits.Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"VS(\d{1,4});FS(\d{1,3});")]
    private static partial Regex Pair();

    [GeneratedRegex(@"SC0,(\d{1,4}),")]
    private static partial Regex Scale();

    [GeneratedRegex(@"PI(Auto|\d{1,4});")]
    private static partial Regex PulsesPerInch();

    [GeneratedRegex(@"SP(\d{1,2});")]
    private static partial Regex Select();
}
