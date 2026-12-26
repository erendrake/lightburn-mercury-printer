using MercuryLaser.Conversion;
using MercuryLaser.Workflow;

namespace MercuryLaser.Tests.Golden;

/// <summary>
/// The regression battery: every folder in Golden/Cases holds a drawing and the exact job it
/// must turn into. A change to the code that changes any job, or any message the person sees,
/// fails here until the expected files are regenerated and the diff is reviewed.
///
/// To accept an intended change: run the tests with MERCURY_UPDATE_GOLDEN=1, then review the
/// changes to expected.txt (and the picture, with tools/render_job.py) before committing.
/// See Golden/Cases/README.md.
/// </summary>
public class GoldenJobTests
{
    public static TheoryData<string> Cases()
    {
        TheoryData<string> data = [];
        foreach (string name in GoldenCase.AllNames()) data.Add(name);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_drawing_still_turns_into_the_same_job(string caseName)
    {
        GoldenCase golden = GoldenCase.Named(caseName);
        (string summary, byte[]? bytes) = Run(golden);

        if (GoldenCase.Updating)
        {
            WriteExpected(golden, summary, bytes);
            return;
        }

        string expectedSummaryPath = golden.PathTo(GoldenCase.ExpectedSummary);
        string expectedJobPath = golden.PathTo(GoldenCase.ExpectedJob);
        Assert.True(File.Exists(expectedSummaryPath),
            $"Golden case {caseName} has no {GoldenCase.ExpectedSummary} yet. Run the tests with {GoldenCase.UpdateVariable}=1 to make it, then review it.");

        string expectedSummary = GoldenSummary.Normalize(File.ReadAllText(expectedSummaryPath));
        byte[]? expectedBytes = File.Exists(expectedJobPath) ? File.ReadAllBytes(expectedJobPath) : null;
        bool summaryMatches = expectedSummary == summary;
        bool bytesMatch = expectedBytes is null ? bytes is null : bytes is not null && expectedBytes.AsSpan().SequenceEqual(bytes);

        if (summaryMatches && bytesMatch)
        {
            DeleteActual(golden);
            return;
        }

        WriteActual(golden, summary, bytes);
        Assert.Fail(Explain(golden, expectedSummary, summary, expectedBytes, bytes));
    }

    [Fact]
    public void There_are_golden_cases()
    {
        // Guards against the folder going missing or being moved, which would pass the theory with no cases.
        Assert.True(GoldenCase.AllNames().Count() >= 10, $"Expected the golden cases in {GoldenCase.CasesFolder}.");
    }

    /// <summary>Converts the case's drawing. A refusal the person could cause is a valid expected outcome.</summary>
    private static (string Summary, byte[]? Bytes) Run(GoldenCase golden)
    {
        try
        {
            LaserJob job = DrawingConverter.ConvertFile(golden.Settings, golden.DrawingPath);
            return (GoldenSummary.ForJob(golden, job), job.Bytes);
        }
        catch (Exception refusal) when (refusal is InvalidOperationException or NotSupportedException or InvalidDataException)
        {
            return (GoldenSummary.ForRefusal(golden, refusal), null);
        }
    }

    private static void WriteExpected(GoldenCase golden, string summary, byte[]? bytes)
    {
        File.WriteAllText(golden.PathTo(GoldenCase.ExpectedSummary), summary);
        string jobPath = golden.PathTo(GoldenCase.ExpectedJob);
        if (bytes is null) File.Delete(jobPath);
        else File.WriteAllBytes(jobPath, bytes);
        DeleteActual(golden);
    }

    private static void WriteActual(GoldenCase golden, string summary, byte[]? bytes)
    {
        DeleteActual(golden);
        File.WriteAllText(golden.PathTo(GoldenCase.ActualSummary), summary);
        if (bytes is not null) File.WriteAllBytes(golden.PathTo(GoldenCase.ActualJob), bytes);
    }

    private static void DeleteActual(GoldenCase golden)
    {
        File.Delete(golden.PathTo(GoldenCase.ActualSummary));
        File.Delete(golden.PathTo(GoldenCase.ActualJob));
    }

    private static string Explain(GoldenCase golden, string expectedSummary, string actualSummary,
                                  byte[]? expectedBytes, byte[]? actualBytes)
    {
        List<string> lines =
        [
            $"Golden case {golden.Name} no longer matches. The new output is beside the expected files:",
            $"  {golden.PathTo(GoldenCase.ActualSummary)}",
        ];
        if (expectedSummary != actualSummary) lines.Add(FirstDifference(expectedSummary, actualSummary));
        lines.Add(DescribeBytes(expectedBytes, actualBytes));
        lines.Add($"If the change is intended, run the tests with {GoldenCase.UpdateVariable}=1 and review the diff before committing.");
        return string.Join("\n", lines);
    }

    private static string FirstDifference(string expected, string actual)
    {
        string[] expectedLines = expected.Split('\n');
        string[] actualLines = actual.Split('\n');
        for (int i = 0; i < Math.Max(expectedLines.Length, actualLines.Length); i++)
        {
            string wanted = i < expectedLines.Length ? expectedLines[i] : "(end of file)";
            string got = i < actualLines.Length ? actualLines[i] : "(end of file)";
            if (wanted != got) return $"First different line of {GoldenCase.ExpectedSummary}, line {i + 1}:\n  expected: {wanted}\n  actual:   {got}";
        }
        return "The summaries differ only in line endings.";
    }

    private static string DescribeBytes(byte[]? expected, byte[]? actual)
    {
        if (expected is null && actual is null) return "Both refuse the drawing.";
        if (expected is null) return "The drawing used to be refused and now makes a job.";
        if (actual is null) return "The drawing used to make a job and is now refused.";
        int length = Math.Min(expected.Length, actual.Length);
        for (int i = 0; i < length; i++)
        {
            if (expected[i] != actual[i])
                return $"Job bytes differ first at offset {i} (expected {expected.Length} bytes, got {actual.Length}).";
        }
        return expected.Length == actual.Length
            ? "Job bytes are identical."
            : $"Job bytes match for {length} bytes, then the lengths differ (expected {expected.Length}, got {actual.Length}).";
    }
}
