using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Reads a LightBurn project file (.lbrn2).
///
/// The file is XML: a list of layers (CutSetting elements, and CutSetting_Img for Image
/// layers, with mode, power, speed, passes) and a list of shapes (Shape elements), each pointing at a layer by CutIndex.
/// The format is not officially documented; docs/lightburn-file-format.md records what
/// we know. Anything not recognised is reported in <see cref="LbrnProject.Notes"/>, never guessed.
/// </summary>
public static class LbrnReader
{
    /// <param name="page">
    /// The page to read, counting from 0. Null means the page that was showing in LightBurn
    /// when the file was saved. A page the file does not have throws <see cref="PageNotFoundException"/>.
    /// </param>
    public static LbrnProject Read(string path, int? page = null) => ReadOrExplain(() => XDocument.Load(path), page);

    /// <summary>Reads a project from XML text. Used by tests.</summary>
    public static LbrnProject Parse(string xml, int? page = null) => ReadOrExplain(() => XDocument.Parse(xml), page);

    /// <summary>
    /// Reads the project. XML that does not hold together, or a number that is not one, means
    /// the file is damaged; the parser's own words would mean nothing to the person at the PC.
    /// </summary>
    private static LbrnProject ReadOrExplain(Func<XDocument> load, int? page)
    {
        try
        {
            return Read(load(), page);
        }
        catch (Exception e) when (e is XmlException or FormatException or OverflowException)
        {
            throw new InvalidDataException(
                "This file is damaged, or it is not a LightBurn file. Open it in LightBurn and save it again.", e);
        }
    }

    private static LbrnProject Read(XDocument document, int? page)
    {
        XElement root = document.Root ?? throw new InvalidDataException("The file is empty.");
        if (root.Name.LocalName != "LightBurnProject")
            throw new InvalidDataException("This is not a LightBurn project file.");
        if (root.Attribute("FormatVersion")?.Value == "0")
            throw new NotSupportedException("This is an old-style .lbrn file. In LightBurn, save it as .lbrn2.");

        LbrnPageLayout pages = LbrnPageLayout.Of(root);
        int chosen = page ?? pages.Saved;
        if (chosen < 0 || chosen >= pages.Count) throw new PageNotFoundException(NoSuchPage(chosen, pages));

        LbrnProject project = new()
        {
            AppVersion = root.Attribute("AppVersion")?.Value ?? "?",
            DeviceName = root.Attribute("DeviceName")?.Value ?? "",
            PageNames = pages.Names,
            Page = chosen,
            SavedPage = pages.Saved,
            PageShapesKnown = pages.ShapesKnown,
            MirrorX = IsTrue(root.Attribute("MirrorX")?.Value),
            MirrorY = IsTrue(root.Attribute("MirrorY")?.Value),
            Thumbnail = ReadThumbnail(root),
            InnerShapesFirst = Optimization(root, "Optimize_InnerToOuter") is not double inner || inner != 0,
            // Order-by settings hold their place in LightBurn's list of orderings, -1 when off.
            OrderByLayer = Optimization(root, "Optimize_ByLayer") is not double byLayer || byLayer >= 0,
        };

        // Image layers keep their settings in their own element, with mostly the same children.
        foreach (XElement cutSetting in root.Elements().Where(e => e.Name.LocalName is "CutSetting" or "CutSetting_Img"))
        {
            project.Layers.Add(ReadLayer(cutSetting));
            if (cutSetting.Elements().Any(e => e.Name.LocalName == "SubLayer"))
                project.Notes.Add($"Layer {Value(cutSetting, "name")} has sub-layers. Only its main settings are used.");
        }

        // Every page is walked, because a copy on one page can use the points spelled out on
        // another, but only the chosen page's shapes are kept. With the layout unknown, all are kept.
        XElement? chosenGroup = pages.ShapesKnown && chosen > 0 ? pages.Groups[chosen - 1] : null;
        LbrnShapeWalker walker = new(project, chosenGroup, keepTopLevel: !pages.ShapesKnown || chosen == 0,
                                     keepEveryPage: !pages.ShapesKnown);
        foreach (XElement shape in root.Elements("Shape")) walker.Walk(shape, Affine.Identity);
        walker.Finish();
        return project;
    }

    /// <summary>A number from the UIPrefs element, where LightBurn keeps its Optimization Settings. Null if absent.</summary>
    private static double? Optimization(XElement root, string name)
    {
        string? text = root.Element("UIPrefs")?.Element(name)?.Attribute("Value")?.Value;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;
    }

    /// <summary>The picture is a PNG, base64-coded in the Source attribute of the Thumbnail element.</summary>
    private static byte[]? ReadThumbnail(XElement root)
    {
        string? source = root.Element("Thumbnail")?.Attribute("Source")?.Value;
        if (string.IsNullOrWhiteSpace(source)) return null;
        try
        {
            return Convert.FromBase64String(source);
        }
        catch (FormatException)
        {
            return null;                    // a damaged picture is not a reason to refuse the drawing
        }
    }

    private static LbrnLayer ReadLayer(XElement cutSetting) => new()
    {
        Index = (int)Number(cutSetting, "index", 0),
        Name = Value(cutSetting, "name") ?? "",
        Mode = cutSetting.Attribute("type")?.Value ?? "Cut",
        Power = Number(cutSetting, "maxPower", 0),
        Speed = Number(cutSetting, "speed", 0),
        Passes = Math.Max(1, (int)Number(cutSetting, "numPasses", 1)),
        Priority = (int)Number(cutSetting, "priority", 0),
        Output = Value(cutSetting, "doOutput") != "0",
        IntervalMm = IntervalOf(cutSetting),
        KerfMm = Number(cutSetting, "kerf", 0),
        MinPower = Number(cutSetting, "minPower", 0),
        ImageMode = Value(cutSetting, "ditherMode"),
        PpiEnabled = Value(cutSetting, "enablePPI") == "1",
        Ppi = Number(cutSetting, "PPI", 200),
        FrequencyOverridden = Value(cutSetting, "overrideFrequency") == "1",
        FrequencyHz = Number(cutSetting, "frequency", 20000),
    };

    /// <summary>
    /// The line interval in mm. An Image layer sets its resolution as a DPI; a Fill layer as an
    /// interval. LightBurn 0.9.24 writes both on every layer, so dpi is only read for Image layers.
    /// </summary>
    private static double IntervalOf(XElement cutSetting)
    {
        double dpi = LbrnLayer.KindOf(cutSetting.Attribute("type")?.Value) == LayerKind.Image ? Number(cutSetting, "dpi", 0) : 0;
        return dpi > 0 ? Length.MillimetresPerInch / dpi : Number(cutSetting, "interval", LbrnLayer.DefaultIntervalMm);
    }

    // Layer settings are child elements with the number in a Value attribute: <speed Value="100"/>.
    private static string? Value(XElement cutSetting, string name) =>
        cutSetting.Element(name)?.Attribute("Value")?.Value;

    private static double Number(XElement cutSetting, string name, double fallback) =>
        Value(cutSetting, name) is string text ? LbrnPathParser.Number(text) : fallback;

    private static string NoSuchPage(int page, LbrnPageLayout pages) => pages.Names.Count > 1
        ? $"This LightBurn file has {pages.Count} pages ({string.Join(", ", pages.Names)}). There is no page {page + 1}."
        : $"This LightBurn file has one page. There is no page {page + 1}.";

    private static bool IsTrue(string? text) => string.Equals(text, "True", StringComparison.OrdinalIgnoreCase);
}
