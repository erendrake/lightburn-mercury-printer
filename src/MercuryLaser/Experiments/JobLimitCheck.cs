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
///
/// It fails closed: a speed or power it cannot read (missing, negative, not a number),
/// a pen below 1 or with no setting, a row whose length cannot be read or runs past the end
/// of the job (the check stops there, since it cannot tell where the row ends), and limits
/// that are not usable numbers each give a warning, so the window refuses the job. An unreadable pair still takes its place in
/// the pen table, so the pens after it stay where they are.
/// </summary>
public static class JobLimitCheck
{
    private const byte Esc = 0x1B;

    private const string Unreadable = "This step has a speed or power the check cannot read. Tell Chris.";
    private const string NoSetting = "This step uses a setting the check cannot find. Tell Chris.";
    private const string UnreadableRow = "This step has a part the check cannot read. Tell Chris.";

    /// <summary>One plain sentence for each speed or power above the limits, for the pens the job uses.</summary>
    public static IReadOnlyList<string> Warnings(LaserJob job, ExperimentLimits limits)
    {
        List<string> warnings = new();
        if (!(limits.MaxSpeed >= 0) || !(limits.MaxPower >= 0))         // NaN fails both comparisons
        {
            warnings.Add($"The limits in {ExperimentOverrides.FileName} cannot be used to check this step. Tell Chris.");
        }

        List<PenSetting?> pens = new();                                 // null: a pair the check cannot read
        List<PenSetting?> sentAgain = new();
        SortedSet<int> used = new();
        bool unreadablePen = Scan(job.Bytes, pens, sentAgain, used, out bool unreadableRow);
        if (unreadableRow) warnings.Add(UnreadableRow);

        List<PenSetting?> checkedSettings = new();
        foreach (int pen in used)
        {
            if (pen < 1 || pen > pens.Count) unreadablePen = true;
            else checkedSettings.Add(pens[pen - 1]);
        }

        checkedSettings.AddRange(sentAgain);

        // Every unreadable pair is named, selected or not: it may have shifted the pens after it.
        if (pens.Contains(null) || sentAgain.Contains(null)) warnings.Add(Unreadable);
        if (unreadablePen) warnings.Add(NoSetting);

        foreach (PenSetting? maybe in checkedSettings)
        {
            if (maybe is not PenSetting setting) continue;              // already named above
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

    /// <summary>
    /// Collects the header pairs, the pairs sent after <c>RS</c>, and the pens selected. A
    /// pair whose VS or FS cannot be read is added as null. Returns true when an SP cannot
    /// be read. <paramref name="unreadableRow"/> is true when a row's length cannot be read or
    /// runs past the end; the scan stops there.
    /// </summary>
    private static bool Scan(byte[] job, List<PenSetting?> pens, List<PenSetting?> sentAgain, SortedSet<int> used,
                             out bool unreadableRow)
    {
        unreadableRow = false;
        int i = 0;
        bool haveSpeed = false;
        int? pendingSpeed = null;                                       // null with haveSpeed: unreadable VS
        bool headerDone = false, unreadablePen = false;
        while (i < job.Length)
        {
            if (job[i] == Esc)
            {
                if (IsRow(job, i, out int payloadStart, out int? length))
                {
                    if (length is not int bytes || bytes > job.Length - payloadStart)
                    {
                        unreadableRow = true;
                        break;
                    }

                    i = payloadStart + bytes;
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
            if (semicolon < 0) break;
            string command = Encoding.Latin1.GetString(job, i, semicolon - i);
            i = semicolon + 1;
            if (command.Length < 2) continue;

            // NumberStyles.None: a sign, a blank or nothing at all does not read.
            int? value = int.TryParse(command.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                ? number
                : null;
            switch (command[..2])
            {
                case "VS":
                    if (haveSpeed) (headerDone ? sentAgain : pens).Add(null);  // a VS with no FS
                    haveSpeed = true;
                    pendingSpeed = value;
                    break;
                case "FS":
                    PenSetting? pair = haveSpeed && pendingSpeed is int speed && value is int power
                        ? new PenSetting(speed, power)
                        : null;
                    (headerDone ? sentAgain : pens).Add(pair);
                    haveSpeed = false;
                    pendingSpeed = null;
                    break;
                case "RS":
                    headerDone = true;                                  // whatever its number
                    break;
                case "SP":
                    if (value is int pen) used.Add(pen);
                    else unreadablePen = true;
                    break;
            }
        }

        if (haveSpeed) (headerDone ? sentAgain : pens).Add(null);
        return unreadablePen;
    }

    private static int Skip(byte[] job, int i)
    {
        int semicolon = Array.IndexOf(job, (byte)';', i);
        return semicolon < 0 ? job.Length : semicolon + 1;
    }

    /// <summary>
    /// True when an <c>ESC*b&lt;n&gt;W</c> row starts at <paramref name="i"/>. <paramref name="length"/>
    /// is its byte count, or null when the digits do not read as a number (too many of them).
    /// </summary>
    private static bool IsRow(byte[] job, int i, out int payloadStart, out int? length)
    {
        payloadStart = 0;
        length = null;
        if (i + 2 >= job.Length || job[i + 1] != (byte)'*' || job[i + 2] != (byte)'b') return false;
        int k = i + 3;
        while (k < job.Length && job[k] >= (byte)'0' && job[k] <= (byte)'9') k++;
        if (k == i + 3 || k >= job.Length || job[k] != (byte)'W') return false;
        length = int.TryParse(Encoding.Latin1.GetString(job, i + 3, k - i - 3), NumberStyles.None, CultureInfo.InvariantCulture, out int count)
            ? count
            : null;
        payloadStart = k + 1;
        return true;
    }
}
