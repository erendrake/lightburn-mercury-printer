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
    public static LbrnProject Read(string path) => Read(XDocument.Load(path));

    /// <summary>Reads a project from XML text. Used by tests.</summary>
    public static LbrnProject Parse(string xml) => Read(XDocument.Parse(xml));

    private static LbrnProject Read(XDocument document)
    {
        XElement root = document.Root ?? throw new InvalidDataException("The file is empty.");
        if (root.Name.LocalName != "LightBurnProject")
            throw new InvalidDataException("This is not a LightBurn project file.");
        if (root.Attribute("FormatVersion")?.Value == "0")
            throw new NotSupportedException("This is an old-style .lbrn file. In LightBurn, save it as .lbrn2.");

        LbrnProject project = new()
        {
            AppVersion = root.Attribute("AppVersion")?.Value ?? "?",
            DeviceName = root.Attribute("DeviceName")?.Value ?? "",
            PageNames = ReadPageNames(root),
            MirrorX = IsTrue(root.Attribute("MirrorX")?.Value),
            MirrorY = IsTrue(root.Attribute("MirrorY")?.Value),
            Thumbnail = ReadThumbnail(root),
        };

        // Image layers keep their settings in their own element, with mostly the same children.
        foreach (XElement cutSetting in root.Elements().Where(e => e.Name.LocalName is "CutSetting" or "CutSetting_Img"))
        {
            project.Layers.Add(ReadLayer(cutSetting));
            if (cutSetting.Elements().Any(e => e.Name.LocalName == "SubLayer"))
                project.Notes.Add($"Layer {Value(cutSetting, "name")} has sub-layers. Only its main settings are used.");
        }

        LbrnShapeWalker walker = new(project);
        foreach (XElement shape in root.Elements("Shape")) walker.Walk(shape, Affine.Identity);
        walker.Finish();
        return project;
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
        double dpi = cutSetting.Attribute("type")?.Value == "Image" ? Number(cutSetting, "dpi", 0) : 0;
        return dpi > 0 ? 25.4 / dpi : Number(cutSetting, "interval", LbrnLayer.DefaultIntervalMm);
    }

    // Layer settings are child elements with the number in a Value attribute: <speed Value="100"/>.
    private static string? Value(XElement cutSetting, string name) =>
        cutSetting.Element(name)?.Attribute("Value")?.Value;

    private static double Number(XElement cutSetting, string name, double fallback) =>
        Value(cutSetting, name) is string text ? LbrnPathParser.Number(text) : fallback;

    /// <summary>
    /// The pages, as LightBurn 2.2.02 saves them (seen in a real two-page file): the first
    /// page's name is the root's Page0Name attribute and its shapes sit at the top level;
    /// every further page is a group with SubType="Page" and its name in Name.
    /// See docs/lightburn-file-format.md.
    /// </summary>
    private static List<string> ReadPageNames(XElement root)
    {
        List<string> names = [];
        while (root.Attribute($"Page{names.Count}Name") is XAttribute listed) names.Add(listed.Value);
        foreach (XElement page in root.Descendants("Shape").Where(IsPage))
            names.Add(page.Attribute("Name")?.Value is { Length: > 0 } given ? given : $"page {names.Count + 1}");

        // A net under a layout not seen yet: the page being looked at cannot be past the last page.
        if (int.TryParse(root.Attribute("CurrentPage")?.Value, out int current) && current > 0)
        {
            while (names.Count <= current) names.Add($"page {names.Count + 1}");
        }
        return names;
    }

    private static bool IsPage(XElement shape) =>
        shape.Attribute("Type")?.Value == "Group" && shape.Attribute("SubType")?.Value == "Page";

    private static bool IsTrue(string? text) => string.Equals(text, "True", StringComparison.OrdinalIgnoreCase);
}
