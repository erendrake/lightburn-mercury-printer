using System.IO.Compression;
using System.Text;

namespace MercuryLaser.Tests.Support;

/// <summary>Builds tiny XPS printouts in memory. An XPS file is a zip with one XML part per page.</summary>
internal static class XpsFile
{
    private const string Namespaces =
        "xmlns=\"http://schemas.microsoft.com/xps/2005/06\" xmlns:x=\"http://schemas.microsoft.com/xps/2005/06/resourcedictionary-key\"";

    /// <summary>One page, 8.5 x 11 inches, containing the given elements.</summary>
    public static string Page(params string[] elements) =>
        $"<FixedPage {Namespaces} Width=\"816\" Height=\"1056\">{string.Concat(elements)}</FixedPage>";

    /// <summary>A zip holding the given pages as Documents/1/Pages/1.fpage, 2.fpage, ...</summary>
    public static ZipArchive WithPages(params string[] pages)
    {
        (string Name, string Content)[] parts = pages
            .Select((xml, i) => ($"Documents/1/Pages/{i + 1}.fpage", xml)).ToArray();
        return WithParts(parts);
    }

    public static ZipArchive WithParts(params (string Name, string Content)[] parts) =>
        new(new MemoryStream(Bytes(parts)), ZipArchiveMode.Read);

    /// <summary>Writes the pages to a temporary .oxps file and returns its path. The caller deletes it.</summary>
    public static string SaveTemp(params string[] pages)
    {
        (string Name, string Content)[] parts = pages
            .Select((xml, i) => ($"Documents/1/Pages/{i + 1}.fpage", xml)).ToArray();
        string path = Path.Combine(Path.GetTempPath(), $"test-{Guid.NewGuid():N}.oxps");
        File.WriteAllBytes(path, Bytes(parts));
        return path;
    }

    private static byte[] Bytes((string Name, string Content)[] parts)
    {
        MemoryStream buffer = new();
        using (ZipArchive zip = new(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, string content) in parts)
            {
                using Stream entry = zip.CreateEntry(name).Open();
                entry.Write(Encoding.UTF8.GetBytes(content));
            }
        }
        return buffer.ToArray();
    }
}
