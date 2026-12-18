namespace MercuryLaser.Sending;

/// <summary>
/// The things worth one last question before a job goes to the laser. Each is a
/// sentence; together they make a single question, so the person is asked once, not
/// once per concern.
/// </summary>
public static class SendConcerns
{
    /// <summary>Sending the very same job again within this long counts as "just sent".</summary>
    public static readonly TimeSpan JustSentWindow = TimeSpan.FromMinutes(10);

    /// <param name="machineProblem">What is wrong with the machine set up in LightBurn, or null.</param>
    /// <param name="unsavedChanges">LightBurn has changes to the drawing that are not in the file.</param>
    /// <param name="fileName">The drawing's file name, for the wording.</param>
    /// <param name="sentJustNow">The record of this same job having just been sent, or null.</param>
    public static IReadOnlyList<string> For(string? machineProblem, bool unsavedChanges, string fileName, SendRecord? sentJustNow)
    {
        List<string> concerns = [];
        if (machineProblem is not null) concerns.Add(machineProblem);
        if (unsavedChanges)
        {
            concerns.Add($"LightBurn has changes to {fileName} that have not been saved. " +
                         "The laser would get the drawing as it was last saved.");
        }
        if (sentJustNow is not null) concerns.Add(SentAgain(sentJustNow.When));
        return concerns;
    }

    /// <summary>The concern for sending the very same job again, sent before at <paramref name="when"/>.</summary>
    public static string SentAgain(DateTimeOffset when) =>
        $"This same job was already sent at {when:t}, and the drawing has not changed since. " +
        "Sending it again puts a second copy on the laser.";

    /// <summary>The question to ask. Only meaningful when there is at least one concern.</summary>
    public static string Question(IReadOnlyList<string> concerns)
    {
        string body = concerns.Count == 1
            ? concerns[0]
            : string.Join(Environment.NewLine + Environment.NewLine, concerns.Select((concern, i) => $"{i + 1}. {concern}"));
        return body + Environment.NewLine + Environment.NewLine + "Send to the laser anyway?";
    }
}
