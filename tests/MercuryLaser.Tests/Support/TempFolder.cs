namespace MercuryLaser.Tests.Support;

/// <summary>A folder of a test's own, deleted with everything in it when the test is done.</summary>
internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("mercury-test-").FullName;

    /// <summary>The path of a file in the folder. The file does not have to exist.</summary>
    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
