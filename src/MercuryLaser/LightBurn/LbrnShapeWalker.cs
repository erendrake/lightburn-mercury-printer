using System.Xml.Linq;
using MercuryLaser.Geometry;
using MercuryLaser.Imaging;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Walks the Shape elements of a LightBurn file and adds each shape's outlines, or
/// picture, to its layer. Holds the state that spans shapes: the shared point and segment lists,
/// and the count of things skipped.
///
/// Shapes on pages other than the chosen one are walked too, so the point and segment
/// lists they spell out are there for copies on the chosen page, but they are not kept
/// and not counted as skipped.
/// </summary>
/// <param name="chosenPage">The page group whose shapes are kept, or null when it is not a group.</param>
/// <param name="keepTopLevel">Whether shapes outside every page group (the first page) are kept.</param>
/// <param name="keepEveryPage">Keep the shapes of every page group: the file's pages are not understood.</param>
internal sealed class LbrnShapeWalker(LbrnProject project, XElement? chosenPage, bool keepTopLevel, bool keepEveryPage)
{
    private bool _keeping = keepTopLevel;

    private readonly Dictionary<string, List<LbrnVertex>> _vertexLists = [];

    // Kept as text: "LineClosed" expands differently for each shape's point count.
    private readonly Dictionary<string, string> _primitiveLists = [];

    private readonly Dictionary<string, int> _skipped = [];

    /// <summary>Reads one shape, and its children if it is a group.</summary>
    /// <param name="parent">The transform of the group this shape sits in.</param>
    public void Walk(XElement shape, Affine parent)
    {
        Affine transform = Transform(shape).Then(parent);
        string? type = shape.Attribute("Type")?.Value;
        switch (type)
        {
            case "Group" when LbrnPageLayout.IsPage(shape):
                bool keptBefore = _keeping;
                _keeping = keepEveryPage || shape == chosenPage;
                foreach (XElement child in shape.Element("Children")?.Elements("Shape") ?? [])
                    Walk(child, transform);
                _keeping = keptBefore;
                break;

            case "Group":
                foreach (XElement child in shape.Element("Children")?.Elements("Shape") ?? [])
                    Walk(child, transform);
                break;

            case "Rect":
                AddToLayer(shape, [LbrnOutlines.Rect(Attr(shape, "W"), Attr(shape, "H"), Attr(shape, "Cr"), transform)]);
                break;

            case "Ellipse":
                AddToLayer(shape, [LbrnOutlines.Ellipse(Attr(shape, "Rx"), Attr(shape, "Ry"), transform)]);
                break;

            case "Polygon":
                AddPolygon(shape, transform);
                break;

            case "Path":
                AddToLayer(shape, PathOutlines(shape, transform));
                break;

            case "Text":
                // LightBurn can store the letter outlines alongside the text. They carry their own
                // placement, so the text object's transform is not applied on top.
                if (shape.Element("BackupPath") is XElement outlines)
                    AddToLayer(shape, PathOutlines(outlines, Transform(outlines).Then(parent)));
                else
                    Skip("text object(s) saved without outlines (in LightBurn: select the text, Edit > Convert to Path)");
                break;

            case "Bitmap":
                AddImage(shape, transform);
                break;

            default:
                Skip($"shape(s) of unknown type \"{type}\"");
                break;
        }
    }

    /// <summary>Call once after the last shape: turns the skip counts into notes.</summary>
    public void Finish()
    {
        foreach ((string what, int count) in _skipped) project.Notes.Add($"Skipped {count} {what}.");
    }

    private void Skip(string what)
    {
        if (_keeping) _skipped[what] = _skipped.GetValueOrDefault(what) + 1;
    }

    private void AddToLayer(XElement shape, List<Subpath> outlines) =>
        LayerOf(shape)?.Paths.AddRange(outlines.Where(o => o.Points.Count >= 2));

    private void AddPolygon(XElement shape, Affine transform)
    {
        int sides = (int)Attr(shape, "N");
        if (sides < 3)
        {
            Skip("polygon(s) with fewer than 3 sides");
            return;
        }
        // Only a pentagon has been compared with LightBurn's own drawing (docs/lightburn-file-format.md).
        string note = $"A polygon with {sides} sides may come out turned. Compare the picture with LightBurn before sending.";
        if (_keeping && sides != 5 && !project.Notes.Contains(note)) project.Notes.Add(note);
        AddToLayer(shape, [LbrnOutlines.Polygon(sides, Attr(shape, "Rx"), Attr(shape, "Ry"), transform)]);
    }

    private LbrnLayer? LayerOf(XElement shape)
    {
        if (!_keeping) return null;
        int index = (int)Attr(shape, "CutIndex");
        LbrnLayer? layer = project.Layers.FirstOrDefault(l => l.Index == index);
        if (layer is null) Skip($"shape(s) on layer {index}, which has no settings in the file");
        return layer;
    }

    /// <summary>A picture: the PNG LightBurn keeps in the Data attribute, with its size, place and adjustments.</summary>
    private void AddImage(XElement shape, Affine transform)
    {
        if (!_keeping) return;                          // on a page that is not being read
        string? data = shape.Attribute("Data")?.Value;
        if (string.IsNullOrWhiteSpace(data))
        {
            Skip("picture(s) saved without the picture itself");
            return;
        }

        GrayImage pixels;
        try
        {
            pixels = PngDecoder.Decode(Convert.FromBase64String(data));
        }
        catch (Exception e) when (e is FormatException or InvalidDataException)
        {
            Skip($"picture(s) that could not be read ({e.Message.TrimEnd('.')})");
            return;
        }

        double width = Attr(shape, "W"), height = Attr(shape, "H");
        if (width <= 0 || height <= 0)
        {
            Skip("picture(s) with no size");
            return;
        }
        ImageAdjustments adjustments = new(
            Gamma: Attr(shape, "Gamma", 1), Brightness: Attr(shape, "Brightness"),
            Contrast: Attr(shape, "Contrast"), EnhanceAmount: Attr(shape, "EnhanceAmount"));
        LayerOf(shape)?.Images.Add(new LbrnImage(pixels, width, height, transform, adjustments));
    }

    private List<Subpath> PathOutlines(XElement path, Affine transform)
    {
        List<LbrnVertex>? vertices = Vertices(path);
        if (vertices is null)
        {
            Skip("path(s) with no points");
            return [];
        }
        List<LbrnPrimitive>? primitives = Primitives(path, vertices.Count);
        if (primitives is null)
        {
            Skip("path(s) with no segment list");
            return [];
        }

        List<Subpath> result = [];
        Subpath? current = null;
        int startIndex = -1, lastIndex = -1;
        foreach (LbrnPrimitive primitive in primitives)
        {
            if (primitive.From >= vertices.Count || primitive.To >= vertices.Count) continue;
            if (primitive.IsCurve && primitive.From == primitive.To)
            {
                Skip("curve(s) that start and end on the same point, which LightBurn does not draw either");
                continue;
            }
            LbrnVertex from = vertices[primitive.From], to = vertices[primitive.To];

            // A segment that does not start where the last one ended begins a new outline.
            if (current is null || primitive.From != lastIndex)
            {
                current = new Subpath();
                current.Points.Add(transform.Apply(from.Position));
                result.Add(current);
                startIndex = primitive.From;
            }

            if (primitive.IsCurve)
            {
                LbrnOutlines.AppendCurve(current, transform.Apply(from.Position), transform.Apply(from.HandleOut),
                                         transform.Apply(to.HandleIn), transform.Apply(to.Position));
            }
            else
            {
                current.Points.Add(transform.Apply(to.Position));
            }

            lastIndex = primitive.To;
            if (lastIndex == startIndex) current.Closed = true;
        }
        return result;
    }

    // Identical shapes share their point and segment lists by ID; only the first copy spells them out.

    private List<LbrnVertex>? Vertices(XElement path)
    {
        string? id = path.Attribute("VertID")?.Value;
        if (path.Element("VertList")?.Value is { Length: > 0 } text)
        {
            List<LbrnVertex> parsed = LbrnPathParser.ParseVertices(text);
            if (id is not null) _vertexLists[id] = parsed;
            return parsed;
        }
        return id is not null && _vertexLists.TryGetValue(id, out List<LbrnVertex>? shared) ? shared : null;
    }

    private List<LbrnPrimitive>? Primitives(XElement path, int vertexCount)
    {
        string? id = path.Attribute("PrimID")?.Value;
        string? text = path.Element("PrimList")?.Value;
        if (text is { Length: > 0 })
        {
            if (id is not null) _primitiveLists[id] = text;
        }
        else if (id is null || !_primitiveLists.TryGetValue(id, out text))
        {
            return null;
        }
        return LbrnPathParser.ParsePrimitives(text, vertexCount);
    }

    private static Affine Transform(XElement element) =>
        element.Element("XForm")?.Value is { Length: > 0 } text ? Affine.Parse(text) : Affine.Identity;

    private static double Attr(XElement element, string name, double fallback = 0) =>
        element.Attribute(name)?.Value is string value ? LbrnPathParser.Number(value) : fallback;
}
