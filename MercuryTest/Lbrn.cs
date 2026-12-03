// Reads a LightBurn project file (.lbrn2).
//
// The file is XML: a list of layers (<CutSetting>, with mode, power, speed, passes)
// and a list of shapes (<Shape>), each pointing at a layer by CutIndex.
// The format is not officially documented. This reader was checked against real
// files from LightBurn 0.9 to 1.4; anything it does not recognise is reported, not guessed.
//
// Coordinates are millimetres, exactly as LightBurn shows them.

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MercuryTest;

public sealed class LbrnLayer
{
    public int Index { get; init; }
    public string Name { get; init; } = "";
    public string Mode { get; init; } = "Cut";      // Cut (Line), Scan (Fill), Offset, Image, Tool
    public double Power { get; init; }
    public double Speed { get; init; }              // the number LightBurn stores (mm/sec)
    public int Passes { get; init; } = 1;
    public int Priority { get; init; }
    public bool Output { get; init; } = true;
    public List<Subpath> Paths { get; } = [];
}

public sealed class LbrnProject
{
    public string AppVersion { get; init; } = "";
    public bool MirrorX { get; init; }
    public bool MirrorY { get; init; }
    public List<LbrnLayer> Layers { get; } = [];
    public List<string> Notes { get; } = [];
}

public static partial class LbrnReader
{
    const double CurveStepMm = 0.15;

    readonly record struct Vertex(double X, double Y, (double X, double Y)? Out, (double X, double Y)? In);
    readonly record struct Primitive(char Kind, int From, int To);

    public static LbrnProject Read(string path)
    {
        XElement root = XDocument.Load(path).Root ?? throw new InvalidDataException("The file is empty.");
        if (root.Name.LocalName != "LightBurnProject")
            throw new InvalidDataException("This is not a LightBurn project file.");
        if (root.Attribute("FormatVersion")?.Value == "0")
            throw new NotSupportedException("This is an old-style .lbrn file. In LightBurn, save it as .lbrn2.");

        var project = new LbrnProject
        {
            AppVersion = root.Attribute("AppVersion")?.Value ?? "?",
            MirrorX = IsTrue(root.Attribute("MirrorX")?.Value),
            MirrorY = IsTrue(root.Attribute("MirrorY")?.Value),
        };

        foreach (var cut in root.Elements("CutSetting"))
        {
            string? Value(string name) => cut.Element(name)?.Attribute("Value")?.Value;
            project.Layers.Add(new LbrnLayer
            {
                Index = (int)Number(Value("index") ?? "0"),
                Name = Value("name") ?? "",
                Mode = cut.Attribute("type")?.Value ?? "Cut",
                Power = Number(Value("maxPower") ?? "0"),
                Speed = Number(Value("speed") ?? "0"),
                Passes = Math.Max(1, (int)Number(Value("numPasses") ?? "1")),
                Priority = (int)Number(Value("priority") ?? "0"),
                Output = Value("doOutput") != "0",
            });
            if (cut.Elements().Any(e => e.Name.LocalName == "SubLayer"))
                project.Notes.Add($"Layer {Value("name")} has sub-layers. Only its main settings are used.");
        }

        var state = new ReadState(project);
        foreach (var shape in root.Elements("Shape")) state.Walk(shape, Affine.Identity);
        state.Finish();
        return project;
    }

    sealed class ReadState(LbrnProject project)
    {
        readonly Dictionary<string, List<Vertex>> _vertexLists = [];
        readonly Dictionary<string, string> _primitiveLists = [];      // kept as text: "LineClosed" depends on the point count
        readonly Dictionary<string, int> _skipped = [];

        void Skip(string what) => _skipped[what] = _skipped.GetValueOrDefault(what) + 1;

        public void Finish()
        {
            foreach (var (what, count) in _skipped) project.Notes.Add($"Skipped {count} {what}.");
        }

        public void Walk(XElement shape, Affine parent)
        {
            Affine transform = Transform(shape).Then(parent);
            switch (shape.Attribute("Type")?.Value)
            {
                case "Group":
                    foreach (var child in shape.Element("Children")?.Elements("Shape") ?? [])
                        Walk(child, transform);
                    break;

                case "Rect":
                    Add(shape, Rect(Attr(shape, "W"), Attr(shape, "H"), Attr(shape, "Cr"), transform));
                    break;

                case "Ellipse":
                    Add(shape, [Ellipse(Attr(shape, "Rx"), Attr(shape, "Ry"), transform)]);
                    break;

                case "Path":
                    Add(shape, PathOutlines(shape, transform));
                    break;

                case "Text":
                    // LightBurn stores the letter outlines alongside the text. They carry their own
                    // placement, so the text object's transform is not applied on top.
                    if (shape.Element("BackupPath") is XElement outlines)
                        Add(shape, PathOutlines(outlines, Transform(outlines).Then(parent)));
                    else
                        Skip("text object(s) saved without outlines (in LightBurn: select the text, Edit > Convert to Path)");
                    break;

                case "Bitmap":
                    Skip("image(s) (pictures are not supported)");
                    break;

                default:
                    Skip($"shape(s) of unknown type \"{shape.Attribute("Type")?.Value}\"");
                    break;
            }
        }

        void Add(XElement shape, List<Subpath> outlines)
        {
            int index = (int)Attr(shape, "CutIndex");
            var layer = project.Layers.FirstOrDefault(l => l.Index == index);
            if (layer is null) { Skip($"shape(s) on layer {index}, which has no settings in the file"); return; }
            layer.Paths.AddRange(outlines.Where(o => o.Points.Count >= 2));
        }

        List<Subpath> PathOutlines(XElement path, Affine transform)
        {
            string? vertexId = path.Attribute("VertID")?.Value, primitiveId = path.Attribute("PrimID")?.Value;

            // Identical shapes share their point and segment lists by ID; only the first copy spells them out.
            List<Vertex> vertices;
            if (path.Element("VertList")?.Value is { Length: > 0 } vertexText)
            {
                vertices = ParseVertices(vertexText);
                if (vertexId is not null) _vertexLists[vertexId] = vertices;
            }
            else if (vertexId is null || !_vertexLists.TryGetValue(vertexId, out vertices!))
            {
                Skip("path(s) with no points");
                return [];
            }

            if (path.Element("PrimList")?.Value is { Length: > 0 } primitiveText)
            {
                if (primitiveId is not null) _primitiveLists[primitiveId] = primitiveText;
            }
            else if (primitiveId is null || !_primitiveLists.TryGetValue(primitiveId, out primitiveText!))
            {
                Skip("path(s) with no segment list");
                return [];
            }
            List<Primitive> primitives = ParsePrimitives(primitiveText, vertices.Count);

            var result = new List<Subpath>();
            Subpath? current = null;
            int startIndex = -1, lastIndex = -1;
            foreach (var p in primitives)
            {
                if (p.From >= vertices.Count || p.To >= vertices.Count) continue;
                Vertex a = vertices[p.From], b = vertices[p.To];
                if (current is null || p.From != lastIndex)
                {
                    current = new Subpath();
                    current.Points.Add(transform.Apply(a.X, a.Y));
                    result.Add(current);
                    startIndex = p.From;
                }
                if (p.Kind == 'B')
                {
                    var c0 = a.Out ?? (a.X, a.Y);
                    var c1 = b.In ?? (b.X, b.Y);
                    Curve(current, transform.Apply(a.X, a.Y), transform.Apply(c0.X, c0.Y),
                          transform.Apply(c1.X, c1.Y), transform.Apply(b.X, b.Y));
                }
                else
                {
                    current.Points.Add(transform.Apply(b.X, b.Y));
                }
                lastIndex = p.To;
                if (lastIndex == startIndex) current.Closed = true;
            }
            return result;
        }
    }

    // ---- shape builders -------------------------------------------------

    static List<Subpath> Rect(double width, double height, double cornerRadius, Affine transform)
    {
        double hw = width / 2, hh = height / 2;               // LightBurn rectangles are centred on their position
        double r = Math.Min(cornerRadius, Math.Min(hw, hh));
        var outline = new Subpath { Closed = true };
        if (r <= 0)
        {
            foreach (var (x, y) in new[] { (-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh), (-hw, -hh) })
                outline.Points.Add(transform.Apply(x, y));
            return [outline];
        }
        // Rounded corners: four quarter circles, joined by the straight edges.
        (double Cx, double Cy, double Start)[] corners =
        [
            (hw - r, -hh + r, -90), (hw - r, hh - r, 0), (-hw + r, hh - r, 90), (-hw + r, -hh + r, 180),
        ];
        int steps = Math.Clamp((int)Math.Ceiling(Math.PI / 2 * r / CurveStepMm), 3, 200);
        foreach (var (cx, cy, start) in corners)
            for (int k = 0; k <= steps; k++)
            {
                double angle = (start + 90.0 * k / steps) * Math.PI / 180;
                outline.Points.Add(transform.Apply(cx + r * Math.Cos(angle), cy + r * Math.Sin(angle)));
            }
        outline.Points.Add(outline.Points[0]);
        return [outline];
    }

    static Subpath Ellipse(double rx, double ry, Affine transform)
    {
        var outline = new Subpath { Closed = true };
        int steps = Math.Clamp((int)Math.Ceiling(2 * Math.PI * Math.Max(rx, ry) / CurveStepMm), 24, 2000);
        for (int k = 0; k <= steps; k++)
        {
            double angle = 2 * Math.PI * (k % steps) / steps;
            outline.Points.Add(transform.Apply(rx * Math.Cos(angle), ry * Math.Sin(angle)));
        }
        return outline;
    }

    static void Curve(Subpath into, (double X, double Y) p0, (double X, double Y) c0,
                      (double X, double Y) c1, (double X, double Y) p1)
    {
        double length = Dist(p0, c0) + Dist(c0, c1) + Dist(c1, p1);
        int steps = Math.Clamp((int)Math.Ceiling(length / CurveStepMm), 2, 500);
        for (int k = 1; k <= steps; k++)
        {
            double t = (double)k / steps, m = 1 - t;
            into.Points.Add((
                m * m * m * p0.X + 3 * m * m * t * c0.X + 3 * m * t * t * c1.X + t * t * t * p1.X,
                m * m * m * p0.Y + 3 * m * m * t * c0.Y + 3 * m * t * t * c1.Y + t * t * t * p1.Y));
        }
    }

    static double Dist((double X, double Y) a, (double X, double Y) b) =>
        Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));

    // ---- parsing --------------------------------------------------------

    const string Num = @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?";

    [GeneratedRegex(@"^\s*(" + Num + @")\s+(" + Num + ")")]
    private static partial Regex PointPattern();

    // "c0x<n>c0y<n>" is the outgoing handle, "c1x<n>c1y<n>" the incoming one.
    // A bare "c0x1" or "c1x1" with no y part means "no handle".
    [GeneratedRegex(@"c0x(" + Num + @")c0y(" + Num + ")")]
    private static partial Regex OutHandlePattern();

    [GeneratedRegex(@"c1x(" + Num + @")c1y(" + Num + ")")]
    private static partial Regex InHandlePattern();

    [GeneratedRegex(@"([A-Za-z])(\d+)\s+(\d+)")]
    private static partial Regex PrimitivePattern();

    static List<Vertex> ParseVertices(string text)
    {
        var result = new List<Vertex>();
        foreach (string part in text.Split('V', StringSplitOptions.RemoveEmptyEntries))
        {
            Match point = PointPattern().Match(part);
            if (!point.Success) continue;
            Match o = OutHandlePattern().Match(part), i = InHandlePattern().Match(part);
            result.Add(new Vertex(
                Number(point.Groups[1].Value), Number(point.Groups[2].Value),
                o.Success ? (Number(o.Groups[1].Value), Number(o.Groups[2].Value)) : null,
                i.Success ? (Number(i.Groups[1].Value), Number(i.Groups[2].Value)) : null));
        }
        return result;
    }

    static List<Primitive> ParsePrimitives(string text, int vertexCount)
    {
        string t = text.Trim();
        var result = new List<Primitive>();
        if (t.StartsWith("LineClosed"))
        {
            for (int i = 0; i < vertexCount; i++) result.Add(new Primitive('L', i, (i + 1) % vertexCount));
        }
        else if (t.StartsWith("LineOpen"))
        {
            for (int i = 0; i + 1 < vertexCount; i++) result.Add(new Primitive('L', i, i + 1));
        }
        else
        {
            foreach (Match m in PrimitivePattern().Matches(t))
                result.Add(new Primitive(m.Groups[1].Value[0],
                                         int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)));
        }
        return result;
    }

    static Affine Transform(XElement element) =>
        element.Element("XForm")?.Value is { Length: > 0 } text ? Affine.Parse(text) : Affine.Identity;

    static double Attr(XElement element, string name) =>
        element.Attribute(name)?.Value is string v ? Number(v) : 0;

    static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    static bool IsTrue(string? text) => string.Equals(text, "True", StringComparison.OrdinalIgnoreCase);
}
