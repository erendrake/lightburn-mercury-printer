using System.Globalization;
using System.Text;
using MercuryLaser.Conversion;
using MercuryLaser.Machine;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Golden;

/// <summary>
/// The readable half of a golden case (expected.txt). The .prn file is what is compared
/// byte for byte; this text says the same thing in a form a person can review in a diff:
/// the report the person sees, and what the laser would do, read back by the independent
/// <see cref="JobDecoder"/>. Line endings are always \n so the file is the same on every system.
/// </summary>
internal static class GoldenSummary
{
    public static string ForJob(GoldenCase golden, LaserJob job)
    {
        DecodedJob decoded = JobDecoder.Decode(job.Bytes);
        StringBuilder text = Header(golden);

        text.Append("\n== Report (what the person sees) ==\n");
        text.Append(Normalize(job.Report).TrimEnd('\n')).Append('\n');
        text.Append("\nWarnings:\n");
        if (job.Warnings.Count == 0) text.Append("  (none)\n");
        foreach (string warning in job.Warnings) text.Append("  - ").Append(Normalize(warning)).Append('\n');

        text.Append("\n== Job (what the laser would do, decoded) ==\n");
        text.Append(Invariant($"Name: {decoded.Name}\n"));
        text.Append(Invariant($"Size: {job.Bytes.Length} bytes\n"));
        text.Append("Pen table (speed in tenths of a percent, power in percent):\n");
        for (int i = 0; i < decoded.Pens.Count; i++)
        {
            PenSetting pen = decoded.Pens[i];
            if (pen == PenSetting.Unused) continue;
            text.Append(Invariant($"  pen {i + 1}: speed {pen.SpeedTenths}, power {pen.PowerPercent}\n"));
        }
        int unused = decoded.Pens.Count(p => p == PenSetting.Unused);
        if (unused > 0) text.Append(Invariant($"  {unused} other pen(s) left at the unused setting\n"));
        text.Append($"Pens selected, in order: {string.Join(", ", decoded.PenSelections)}\n");

        foreach (int pen in decoded.PenSelections.Distinct())
        {
            List<DecodedRow> rows = decoded.RowsFor(pen).ToList();
            List<CutSegment> cuts = decoded.CutsFor(pen).ToList();
            text.Append(Invariant($"Pen {pen}:\n"));
            if (rows.Count > 0)
            {
                (int left, int top, int right, int bottom) = decoded.EngravedBounds(pen);
                int rightToLeft = rows.Count(r => !r.LeftToRight);
                text.Append(Invariant($"  engraves {rows.Count} rows ({rightToLeft} right to left), {decoded.BurnedPixels(pen).Count} pixels, "));
                text.Append(Invariant($"x {left} to {right}, y {top} to {bottom}\n"));
                List<DecodedRow> gray = rows.Where(r => r.Gray).ToList();
                if (gray.Count > 0)
                {
                    List<byte> levels = gray.SelectMany(r => r.Pixels).Where(level => level != 0).ToList();
                    string range = levels.Count == 0 ? "all blank" : Invariant($"levels {levels.Min()} to {levels.Max()}");
                    text.Append(Invariant($"  {gray.Count} of those rows are 3D mode, {range}\n"));
                }
            }
            if (cuts.Count > 0)
            {
                int cutLeft = cuts.Min(c => Math.Min(c.From.X, c.To.X)), cutRight = cuts.Max(c => Math.Max(c.From.X, c.To.X));
                int cutTop = cuts.Min(c => Math.Min(c.From.Y, c.To.Y)), cutBottom = cuts.Max(c => Math.Max(c.From.Y, c.To.Y));
                text.Append(Invariant($"  cuts {cuts.Count} segments, x {cutLeft} to {cutRight}, y {cutTop} to {cutBottom}\n"));
            }
        }
        text.Append(Invariant($"Head ends at {decoded.End.X}, {decoded.End.Y}\n"));

        text.Append("\n== Picture ==\n");
        text.Append(TextPicture.Draw(decoded));

        text.Append("\n== Commands (everything except the engraved rows) ==\n");
        foreach (string command in decoded.Commands) text.Append(command).Append('\n');
        return text.ToString();
    }

    /// <summary>The summary for a drawing that is refused: the message is what the person would read.</summary>
    public static string ForRefusal(GoldenCase golden, Exception refusal)
    {
        StringBuilder text = Header(golden);
        text.Append("\n== Refused ==\n");
        text.Append(refusal.GetType().Name).Append('\n');
        text.Append(Normalize(refusal.Message)).Append('\n');
        return text.ToString();
    }

    private static StringBuilder Header(GoldenCase golden)
    {
        StringBuilder text = new();
        text.Append($"Golden case: {golden.Name}\n");
        text.Append($"Drawing: {Path.GetFileName(golden.DrawingPath)}\n");
        text.Append($"Settings: {(golden.HasOwnSettings ? GoldenCase.SettingsFile : "built-in defaults")}\n");
        return text;
    }

    public static string Normalize(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
