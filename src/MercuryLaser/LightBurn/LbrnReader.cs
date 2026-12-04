using System.Xml.Linq;
using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Reads a LightBurn project file (.lbrn2).
///
/// The file is XML: a list of layers (CutSetting elements, with mode, power, speed,
/// passes) and a list of shapes (Shape elements), each pointing at a layer by CutIndex.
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
            MirrorX = IsTrue(root.Attribute("MirrorX")?.Value),
            MirrorY = IsTrue(root.Attribute("MirrorY")?.Value),
            Thumbnail = ReadThumbnail(root),
        };

        foreach (XElement cutSetting in root.Elements("CutSetting"))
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
    };

    // Layer settings are child elements with the number in a Value attribute: <speed Value="100"/>.
    private static string? Value(XElement cutSetting, string name) =>
        cutSetting.Element(name)?.Attribute("Value")?.Value;

    private static double Number(XElement cutSetting, string name, double fallback) =>
        Value(cutSetting, name) is string text ? LbrnPathParser.Number(text) : fallback;

    private static bool IsTrue(string? text) => string.Equals(text, "True", StringComparison.OrdinalIgnoreCase);
}
