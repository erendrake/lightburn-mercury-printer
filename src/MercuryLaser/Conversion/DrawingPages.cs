namespace MercuryLaser.Conversion;

/// <summary>
/// The pages of a LightBurn file that has more than one, and which of them the job was made from.
/// </summary>
/// <param name="Names">Every page's name, in LightBurn's order.</param>
/// <param name="Sent">The page in the job, counting from 0.</param>
/// <param name="Saved">The page that was showing in LightBurn when the file was saved, counting from 0.</param>
public sealed record DrawingPages(IReadOnlyList<string> Names, int Sent, int Saved)
{
    /// <summary>The page in the job, the way a person reads it: page 2 of 3, "Back".</summary>
    public string Describe() => $"page {Sent + 1} of {Names.Count}, \"{Names[Sent]}\"";
}
