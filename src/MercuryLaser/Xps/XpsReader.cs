using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using MercuryLaser.Geometry;

namespace MercuryLaser.Xps;

/// <summary>
/// Reads a drawing that was printed to the "Microsoft XPS Document Writer".
///
/// An .xps / .oxps file is a zip. Inside is one XML page made of Path elements:
/// each has a shape, and a Fill color, a Stroke color, or both. That is all we need.
/// </summary>
public static class XpsReader
{
    public static XpsPage Read(string path)
    {
        try
        {
            using ZipArchive zip = ZipFile.OpenRead(path);
            return Read(zip);
        }
        catch (Exception e) when (e is XmlException or FormatException or OverflowException)
        {
            throw new InvalidDataException("This printout is damaged. Print the drawing to a file again.", e);
        }
    }

    public static XpsPage Read(ZipArchive zip)
    {
        List<ZipArchiveEntry> pages = zip.Entries
            .Where(e => e.FullName.EndsWith(".fpage", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase).ToList();
        if (pages.Count == 0) throw new InvalidDataException("No page found. Is this an XPS file?");

        XElement root = LoadXml(pages[0]);
        XpsPage page = new()
        {
            Width = Number(root.Attribute("Width")?.Value ?? "0"),
            Height = Number(root.Attribute("Height")?.Value ?? "0"),
        };
        if (pages.Count > 1) page.Warnings.Add($"The file has {pages.Count} pages. Only the first was used.");

        XpsPageReader reader = new(zip, pages[0].FullName, page);
        reader.LoadResources(root);
        reader.Walk(root, Affine.Identity);
        reader.Finish();
        return page;
    }

    internal static XElement LoadXml(ZipArchiveEntry entry)
    {
        using Stream stream = entry.Open();
        return XDocument.Load(stream).Root ?? throw new InvalidDataException($"{entry.FullName} is empty.");
    }

    internal static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);
}
