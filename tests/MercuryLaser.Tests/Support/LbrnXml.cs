using System.Globalization;

namespace MercuryLaser.Tests.Support;

/// <summary>
/// Builds small LightBurn project files as text, so each test shows exactly the XML it
/// depends on. The shapes follow what real files look like; see docs/lightburn-file-format.md.
/// </summary>
internal static class LbrnXml
{
    public const string NoTransform = "1 0 0 1 0 0";

    public static string Project(params string[] elements) =>
        Project(mirrorY: false, elements);

    public static string Project(bool mirrorY, params string[] elements) =>
        Project(deviceName: null, mirrorY, elements);

    /// <summary>A project saved while LightBurn was set up for the named device ("No Machine" when it had none).</summary>
    public static string ProjectSavedFor(string deviceName, params string[] elements) =>
        Project(deviceName, mirrorY: false, elements);

    /// <summary>
    /// A project with the named pages, the way LightBurn 2.2.02 saves them: the first page's name
    /// on the root element and its shapes at the top level, every further page a group with
    /// SubType="Page". The elements go on the first page; the other pages are empty.
    /// </summary>
    public static string ProjectWithPages(string[] pageNames, params string[] elements)
    {
        string first = pageNames.Length > 0 ? $" CurrentPage=\"0\" Page0Name=\"{pageNames[0]}\"" : "";
        string[] all = [.. elements, .. pageNames.Skip(1).Select(name => PageGroup(name))];
        return Project(all).Replace(" FormatVersion=\"1\"", $" FormatVersion=\"1\"{first}");
    }

    /// <summary>The same project, saved while the given page (counting from 0) was showing in LightBurn.</summary>
    public static string SavedOnPage(string projectXml, int page) =>
        projectXml.Replace(" CurrentPage=\"0\"", $" CurrentPage=\"{page}\"");

    /// <summary>A page after the first: a group marked as a page, holding that page's shapes.</summary>
    public static string PageGroup(string name, params string[] shapes) =>
        $"""
        <Shape Type="Group" SubType="Page" Name="{name}">
          <XForm>1 0 0 1 0 0</XForm>
          <Children>
          {string.Join("\n", shapes)}
          </Children>
        </Shape>
        """;

    private static string Project(string? deviceName, bool mirrorY, string[] elements) =>
        $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <LightBurnProject AppVersion="2.2.02"{(deviceName is null ? "" : $" DeviceName=\"{deviceName}\"")} FormatVersion="1" MirrorX="False" MirrorY="{(mirrorY ? "True" : "False")}">
        {string.Join("\n", elements)}
        </LightBurnProject>
        """;

    /// <summary>
    /// A layer. <paramref name="type"/> is Cut (Line), Scan (Fill), Offset, Image or Tool.
    /// <paramref name="interval"/> is the line interval in mm; left out, as LightBurn does for its default 0.1 mm.
    /// <paramref name="extra"/> is more setting elements, written as they are.
    /// </summary>
    public static string Layer(int index, string type = "Cut", double power = 20, double speed = 100,
                               int passes = 1, int priority = 0, bool output = true, string? name = null,
                               double? interval = null, string extra = "") =>
        $"""
        <CutSetting type="{type}">
          <index Value="{index}"/>
          <name Value="{name ?? $"C{index:00}"}"/>
          <maxPower Value="{N(power)}"/>
          <speed Value="{N(speed)}"/>
          <numPasses Value="{passes}"/>
          <priority Value="{priority}"/>
          <doOutput Value="{(output ? 1 : 0)}"/>
          {(interval is double mm ? $"<interval Value=\"{N(mm)}\"/>" : "")}
          {extra}
        </CutSetting>
        """;

    /// <summary>
    /// An Image layer, the way LightBurn 2.2.02 saves one: its own element, CutSetting_Img.
    /// <paramref name="mode"/> is the Image Mode as stored (ditherMode); null leaves it out.
    /// <paramref name="dpi"/> is left out when null, as LightBurn does for its default.
    /// </summary>
    public static string ImageLayer(int index, string? mode = "stucki", double power = 20, double speed = 100,
                                    double? dpi = null, int passes = 1, int priority = 0, bool output = true,
                                    string? name = null, string extra = "") =>
        $"""
        <CutSetting_Img type="Image">
          <index Value="{index}"/>
          <name Value="{name ?? $"C{index:00}"}"/>
          <maxPower Value="{N(power)}"/>
          <maxPower2 Value="{N(power)}"/>
          <speed Value="{N(speed)}"/>
          <numPasses Value="{passes}"/>
          <priority Value="{priority}"/>
          <doOutput Value="{(output ? 1 : 0)}"/>
          {(mode is null ? "" : $"<ditherMode Value=\"{mode}\"/>")}
          {(dpi is double d ? $"<dpi Value=\"{N(d)}\"/>" : "")}
          {extra}
        </CutSetting_Img>
        """;

    /// <summary>
    /// A picture, as LightBurn stores it: the PNG in Data, its size before the transform in W and H,
    /// and the Adjust Image settings as attributes. <paramref name="attributes"/> replaces LightBurn's
    /// default adjustments when given.
    /// </summary>
    public static string Bitmap(int layer, byte[] png, double width, double height, string transform = NoTransform,
                                string? attributes = null) =>
        $"""
        <Shape Type="Bitmap" CutIndex="{layer}" W="{N(width)}" H="{N(height)}" {attributes ?? DefaultAdjustments} File="" SourceHash="0" Data="{System.Convert.ToBase64String(png)}">
          <XForm>{transform}</XForm>
        </Shape>
        """;

    /// <summary>What LightBurn writes on a picture nobody has adjusted.</summary>
    public const string DefaultAdjustments =
        "Gamma=\"1\" Contrast=\"0\" Brightness=\"0\" EnhanceAmount=\"0\" EnhanceRadius=\"0\" EnhanceDenoise=\"0\"";

    /// <summary>A rectangle centred on (centerX, centerY), as LightBurn stores it.</summary>
    public static string Rect(int layer, double width, double height, double centerX, double centerY, double cornerRadius = 0) =>
        $"""
        <Shape Type="Rect" CutIndex="{layer}" W="{N(width)}" H="{N(height)}" Cr="{N(cornerRadius)}">
          <XForm>1 0 0 1 {N(centerX)} {N(centerY)}</XForm>
        </Shape>
        """;

    public static string Ellipse(int layer, double radiusX, double radiusY, double centerX, double centerY) =>
        $"""
        <Shape Type="Ellipse" CutIndex="{layer}" Rx="{N(radiusX)}" Ry="{N(radiusY)}">
          <XForm>1 0 0 1 {N(centerX)} {N(centerY)}</XForm>
        </Shape>
        """;

    /// <summary>A path. Leave a list out (null) to refer to one an earlier shape defined under the same ID.</summary>
    public static string Path(int layer, string? vertices, string? primitives, string transform = NoTransform,
                              int? vertId = null, int? primId = null) =>
        $"""
        <Shape Type="Path" CutIndex="{layer}"{Id("VertID", vertId)}{Id("PrimID", primId)}>
          <XForm>{transform}</XForm>
          {(vertices is null ? "" : $"<VertList>{vertices}</VertList>")}
          {(primitives is null ? "" : $"<PrimList>{primitives}</PrimList>")}
        </Shape>
        """;

    /// <summary>A closed square path with its lower-left corner at (left, bottom).</summary>
    public static string Square(int layer, double left, double bottom, double size) =>
        Path(layer, Corners((left, bottom), (left + size, bottom), (left + size, bottom + size), (left, bottom + size)), "LineClosed");

    /// <summary>A vertex list of plain corners, with LightBurn's "no handle" markers.</summary>
    public static string Corners(params (double X, double Y)[] points) =>
        string.Concat(points.Select(p => $"V{N(p.X)} {N(p.Y)}c0x1c1x1"));

    public static string Group(string transform, params string[] children) =>
        $"""
        <Shape Type="Group" CutIndex="0">
          <XForm>{transform}</XForm>
          <Children>
          {string.Join("\n", children)}
          </Children>
        </Shape>
        """;

    private static string Id(string name, int? value) => value is null ? "" : $" {name}=\"{value}\"";

    private static string N(double value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// LightBurn's Optimization Settings as it saves them. An order-by value is its place in the
    /// list of orderings, -1 when off; LightBurn's default is by layer (0), then by priority (1).
    /// </summary>
    public static string OptimizationSettings(bool innerToOuter = true, int byLayer = 0) =>
        $"""
        <UIPrefs>
          <Optimize_ByLayer Value="{byLayer}"/>
          <Optimize_ByGroup Value="-1"/>
          <Optimize_ByPriority Value="1"/>
          <Optimize_InnerToOuter Value="{(innerToOuter ? 1 : 0)}"/>
        </UIPrefs>
        """;
}
