using System.IO.Compression;
using System.Xml.Linq;
using MercuryLaser.Geometry;

namespace MercuryLaser.Xps;

/// <summary>
/// Walks one XPS page and collects its shapes. Holds the page's resource dictionary
/// (shared brushes and geometries referred to as {StaticResource key}) and the counts
/// of things skipped.
/// </summary>
internal sealed class XpsPageReader(ZipArchive zip, string pagePath, XpsPage page)
{
    private readonly Dictionary<string, XElement> _resources = [];
    private int _textRuns;
    private int _fancyFills;

    /// <summary>Reads the resource dictionaries attached to <paramref name="owner"/>, inline or in a separate part.</summary>
    public void LoadResources(XElement owner)
    {
        foreach (XElement holder in owner.Elements().Where(e => e.Name.LocalName.EndsWith(".Resources")))
            foreach (XElement dictionary in holder.Elements().Where(e => e.Name.LocalName == "ResourceDictionary"))
            {
                XElement content = dictionary;
                if (dictionary.Attribute("Source")?.Value is string source)
                {
                    string full = source.StartsWith('/')
                        ? source.TrimStart('/')
                        : (Path.GetDirectoryName(pagePath)?.Replace('\\', '/') + "/" + source);
                    ZipArchiveEntry entry = zip.Entries.FirstOrDefault(
                                                e => string.Equals(e.FullName, full, StringComparison.OrdinalIgnoreCase))
                                            ?? throw new InvalidDataException($"Missing part {source}.");
                    content = XpsReader.LoadXml(entry);
                }
                foreach (XElement item in content.Elements())
                    if (item.Attributes().FirstOrDefault(a => a.Name.LocalName == "Key")?.Value is string key)
                        _resources[key] = item;
            }
    }

    /// <summary>Reads every shape under <paramref name="element"/>, descending into canvases.</summary>
    public void Walk(XElement element, Affine toPage)
    {
        foreach (XElement child in element.Elements())
        {
            string name = child.Name.LocalName;
            if (name.Contains('.')) continue;                    // property elements, handled by their owner
            switch (name)
            {
                case "Canvas":
                    LoadResources(child);
                    Walk(child, Transform(child).Then(toPage));
                    break;
                case "Path":
                    ReadPath(child, toPage);
                    break;
                case "Glyphs":
                    _textRuns++;
                    break;
                default:
                    page.Warnings.Add($"Skipped an unsupported item ({name}).");
                    break;
            }
        }
    }

    /// <summary>Call once after walking: turns the skip counts into warnings.</summary>
    public void Finish()
    {
        if (_textRuns > 0)
            page.Warnings.Add($"{_textRuns} piece(s) of text were skipped. Convert text to curves before printing.");
        if (_fancyFills > 0)
            page.Warnings.Add($"{_fancyFills} shape(s) with a picture or gradient fill were skipped.");
    }

    private void ReadPath(XElement path, Affine toPage)
    {
        if (path.Attribute("Opacity")?.Value is string opacity && XpsReader.Number(opacity) == 0) return;

        Affine transform = Transform(path).Then(toPage);
        Rgb? fill = Brush(path, "Fill"), stroke = Brush(path, "Stroke");
        if (fill is null && stroke is null) return;

        // The outline is either abbreviated geometry right in the Data attribute, or a
        // PathGeometry element (inline, or a shared resource) with a Figures attribute.
        string? data = path.Attribute("Data")?.Value;
        if (data is null || data.StartsWith('{'))
        {
            XElement geometry = data is null
                ? path.Elements().FirstOrDefault(e => e.Name.LocalName == "Path.Data")?.Elements().FirstOrDefault()
                  ?? throw new InvalidDataException("A shape has no outline data.")
                : Resource(data);
            data = geometry.Attribute("Figures")?.Value
                   ?? throw new NotSupportedException("This kind of shape description is not supported yet.");
            bool geometryEvenOdd = geometry.Attribute("FillRule")?.Value != "NonZero";
            if (geometry.Attribute("Transform")?.Value is string own)
                transform = Affine.Parse(own).Then(transform);
            data = (geometryEvenOdd ? "F0 " : "F1 ") + data;
        }

        List<Subpath> subpaths = XpsGeometryParser.Parse(data, transform, out bool evenOdd);
        if (subpaths.Count > 0)
            page.Shapes.Add(new XpsShape { Subpaths = subpaths, EvenOdd = evenOdd, Fill = fill, Stroke = stroke });
    }

    private Rgb? Brush(XElement path, string property)
    {
        string? value = path.Attribute(property)?.Value;
        if (value is null)
        {
            XElement? holder = path.Elements().FirstOrDefault(e => e.Name.LocalName == "Path." + property);
            if (holder is null) return null;
            return SolidColor(holder.Elements().First());
        }
        return value.StartsWith('{') ? SolidColor(Resource(value)) : Rgb.Parse(value);
    }

    private Rgb? SolidColor(XElement brush)
    {
        if (brush.Name.LocalName != "SolidColorBrush")
        {
            _fancyFills++;
            return null;
        }
        return Rgb.Parse(brush.Attribute("Color")?.Value ?? "#00000000");
    }

    private XElement Resource(string reference)
    {
        string key = reference.Trim('{', '}').Replace("StaticResource", "").Trim();
        return _resources.TryGetValue(key, out XElement? found)
            ? found
            : throw new InvalidDataException($"Missing resource \"{key}\".");
    }

    private static Affine Transform(XElement element)
    {
        if (element.Attribute("RenderTransform")?.Value is string text) return Affine.Parse(text);
        string? matrix = element.Elements()
            .FirstOrDefault(e => e.Name.LocalName.EndsWith(".RenderTransform"))?.Elements().FirstOrDefault()
            ?.Attribute("Matrix")?.Value;
        return matrix is null ? Affine.Identity : Affine.Parse(matrix);
    }
}
