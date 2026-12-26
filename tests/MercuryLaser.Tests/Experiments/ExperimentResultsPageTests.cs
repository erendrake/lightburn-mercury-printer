using System.Text.RegularExpressions;
using MercuryLaser.Experiments;
using MercuryLaser.Tests.Support;

namespace MercuryLaser.Tests.Experiments;

/// <summary>
/// Keeps docs/experiment-results.md in one shape and in step with the catalog: a new experiment, a
/// new version or a retirement fails here until its line on the page says so.
/// </summary>
public class ExperimentResultsPageTests
{
    private const string NoRun = "No run on record";
    private const string NoResult = "Sent, no result";
    private const string Retired = "Retired";
    private const string RunsHeader = "| Date | Version, step | Material and setup | What happened | Verdict |";
    private static readonly string[] States = ["Answered", "Partly answered", NoResult, NoRun];
    private static readonly string[] Verdicts = ["**Confirmed", "**Likely", "**Open"];
    private static readonly string[] Page = File.ReadAllLines(TestFiles.PathTo("experiment-results.md"));

    [Fact]
    public void Every_experiment_has_one_line_at_a_glance_in_number_order()
    {
        IEnumerable<int> expected = ExperimentCatalog.All.Select(e => e.Number).Concat(ExperimentCatalog.Retired).Order();
        Assert.Equal(expected, Glance().Select(row => int.Parse(row[0])));
    }

    [Fact]
    public void The_line_at_a_glance_matches_the_catalog()
    {
        foreach (string[] row in Glance())
        {
            int number = int.Parse(row[0]);
            Assert.True(States.Contains(row[3]), $"Experiment {number}: \"{row[3]}\" is not a state");
            if (ExperimentCatalog.Retired.Contains(number))
            {
                Assert.True(row[2] == Retired, $"Experiment {number} is retired, but its version says \"{row[2]}\"");
                continue;
            }

            Experiment experiment = ExperimentCatalog.Get(number);
            Assert.Equal(experiment.Title, row[1]);
            Assert.True(row[2] == experiment.Version.ToString(), $"Experiment {number} is version {experiment.Version}, the page says \"{row[2]}\"");
        }
    }

    [Fact]
    public void An_experiment_has_a_section_exactly_when_it_has_a_result()
    {
        IEnumerable<string> expected = Glance().Where(row => row[3] is not (NoRun or NoResult)).Select(row => $"## {row[0]}. {row[1]}");
        Assert.Equal(expected, Page.Where(line => Regex.IsMatch(line, @"^## \d")));
    }

    [Fact]
    public void Every_section_has_the_same_parts_and_every_run_has_a_verdict()
    {
        foreach (string[] section in Sections())
        {
            string heading = section[0];
            int question = Array.FindIndex(section, line => line.StartsWith("**Question:** ", StringComparison.Ordinal));
            int answer = Array.FindIndex(section, line => line.StartsWith("**Answer:** ", StringComparison.Ordinal));
            int open = Array.FindIndex(section, line => line.StartsWith("**Open:** ", StringComparison.Ordinal));
            int runs = Array.IndexOf(section, RunsHeader);
            Assert.True(question > 0 && question < answer && answer < open && open < runs, $"\"{heading}\" needs Question, Answer, Open and a Runs table, in that order");

            List<string[]> rows = section.Skip(runs + 2).TakeWhile(line => line.StartsWith('|')).Select(Cells).ToList();
            Assert.True(rows.Count > 0, $"\"{heading}\" has no runs");
            foreach (string[] row in rows)
            {
                Assert.True(row.Length == 5, $"\"{heading}\", {row[0]}: a run has 5 columns");
                Assert.True(Regex.IsMatch(row[0], @"^(Reported )?\d{4}-\d\d-\d\d$"), $"\"{heading}\": \"{row[0]}\" is not a date");
                Assert.True(Verdicts.Any(verdict => row[4].StartsWith(verdict, StringComparison.Ordinal)), $"\"{heading}\", {row[0]}: the verdict must start with Confirmed, Likely or Open");
            }
        }
    }

    /// <summary>The rows of the "At a glance" table: number, title, version, state, what we know.</summary>
    private static List<string[]> Glance() =>
        Page.SkipWhile(line => line != "## At a glance").Skip(1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
            .Where(line => Regex.IsMatch(line, @"^\| \d")).Select(Cells).ToList();

    /// <summary>Each numbered section, its heading first.</summary>
    private static IEnumerable<string[]> Sections()
    {
        for (int i = 0; i < Page.Length; i++)
        {
            if (!Regex.IsMatch(Page[i], @"^## \d")) continue;
            yield return [Page[i], .. Page.Skip(i + 1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))];
        }
    }

    private static string[] Cells(string row) => row.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();
}
