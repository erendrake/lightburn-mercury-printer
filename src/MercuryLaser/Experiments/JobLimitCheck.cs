using System.Globalization;
using System.Text;
using MercuryLaser.Conversion;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments;

/// <summary>
/// Reads the pens a finished job actually selects and reports any that run faster or
/// stronger than the limits in experiments.json. It reads the job itself, so an override
/// that slips past the parameter checks still gets caught.
///
/// The header's pairs run up to <c>RS</c>: usually 16, 17 when the job tries a 17th pen,
/// and <c>SP17</c> uses the 17th. Pairs sent again after the header (settings changed
/// partway through) are all checked whether or not a pen is selected afterwards, since
/// which pen a single such pair sets is not known. Shape probes burn with the pen
/// selected before them, so they need nothing extra here.
/// </summary>
public static class JobLimitCheck
{
    private const byte Esc = 0x1B;

    /// <summary>One plain sentence for each speed or power above the limits, for the pens the job uses.</summary>
    public static IReadOnlyList<string> Warnings(LaserJob job, ExperimentLimits limits)
    {
        List<PenSetting> pens = new();
        List<PenSetting> sentAgain = new();
        SortedSet<int> used = new();
        Scan(job.Bytes, pens, sentAgain, used);

        List<PenSetting> checkedSettings = new();
        foreach (int pen in used)
        {
            if (pen < 1 || pen > pens.Count) continue;
            checkedSettings.Add(pens[pen - 1]);
        }

        checkedSettings.AddRange(sentAgain);

        List<string> warnings = new();
        foreach (PenSetting setting in checkedSettings)
        {
            double speed = setting.SpeedTenths / 10.0;
            if (speed > limits.MaxSpeed)
            {
                warnings.Add($"This step runs at speed {Show(speed)}, above the limit of {Show(limits.MaxSpeed)} in {ExperimentOverrides.FileName}.");
            }

            if (setting.PowerPercent > limits.MaxPower)
            {
                warnings.Add($"This step runs at power {Show(setting.PowerPercent)}, above the limit of {Show(limits.MaxPower)} in {ExperimentOverrides.FileName}.");
            }
        }

        return warnings.Distinct().ToList();
    }

    private static string Show(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static void Scan(byte[] job, List<PenSetting> pens, List<PenSetting> sentAgain, SortedSet<int> used)
    {
        int i = 0;
        int? pendingSpeed = null;
        bool headerDone = false;
        while (i < job.Length)
        {
            if (job[i] == Esc)
            {
                if (IsRow(job, i, out int payloadStart, out int length))
                {
                    i = payloadStart + length;
                }
                else if (i + 2 < job.Length && job[i + 1] == (byte)'%' && job[i + 2] == (byte)'N')
                {
                    int end = Array.IndexOf(job, Esc, i + 1);
                    i = end < 0 ? job.Length : end;
                }
                else
                {
                    i = Skip(job, i);
                }

                continue;
            }

            int semicolon = Array.IndexOf(job, (byte)';', i);
            if (semicolon < 0) return;
            string command = Encoding.Latin1.GetString(job, i, semicolon - i);
            i = semicolon + 1;
            if (command.Length < 2 || !int.TryParse(command.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int value)) continue;
            switch (command[..2])
            {
                case "VS":
                    pendingSpeed = value;
                    break;
                case "FS" when pendingSpeed is int speed:
                    (headerDone ? sentAgain : pens).Add(new PenSetting(speed, value));
                    pendingSpeed = null;
                    break;
                case "RS":
                    headerDone = true;
                    break;
                case "SP":
                    used.Add(value);
                    break;
            }
        }
    }

    private static int Skip(byte[] job, int i)
    {
        int semicolon = Array.IndexOf(job, (byte)';', i);
        return semicolon < 0 ? job.Length : semicolon + 1;
    }

    private static bool IsRow(byte[] job, int i, out int payloadStart, out int length)
    {
        payloadStart = 0;
        length = 0;
        if (i + 2 >= job.Length || job[i + 1] != (byte)'*' || job[i + 2] != (byte)'b') return false;
        int k = i + 3;
        while (k < job.Length && job[k] >= (byte)'0' && job[k] <= (byte)'9') k++;
        if (k == i + 3 || k >= job.Length || job[k] != (byte)'W') return false;
        length = int.Parse(Encoding.Latin1.GetString(job, i + 3, k - i - 3), CultureInfo.InvariantCulture);
        payloadStart = k + 1;
        return true;
    }
}
