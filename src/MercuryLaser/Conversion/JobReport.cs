using System.Text;

namespace MercuryLaser.Conversion;

/// <summary>Writes a job's description as text: a table of its pens, where the drawing sits, and the notes.</summary>
internal static class JobReport
{
    /// <summary>The whole description as plain text, for the command line.</summary>
    public static string Text(List<PenSummary> pens, string placement, IReadOnlyList<string> notes, SpeedUnit unit)
    {
        StringBuilder report = new();
        report.AppendLine($"Pen  Name        Kind     Power  {unit.Label,6}  Speed %  Passes  Work");
        foreach (PenSummary pen in pens)
        {
            report.AppendLine($"{pen.Number,3}  {pen.Name,-10}  {pen.Kind,-7}  {pen.Power,5:0.#}  " +
                              $"{pen.SpeedIn(unit),6}  {pen.Speed,7:0.#}  {pen.Passes,6}  {pen.Work}");
        }
        report.AppendLine();
        report.AppendLine(placement);
        foreach (string note in notes) report.AppendLine($"Note: {note}");
        return report.ToString();
    }
}
