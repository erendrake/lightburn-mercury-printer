// Reads a drawing that was printed to the "Microsoft XPS Document Writer".
//
// An .xps / .oxps file is a zip. Inside is one XML page made of <Path> elements:
// each has a shape, and a Fill color, a Stroke color, or both. That is all we need.
// Uses only what ships with .NET.

using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;

namespace MercuryTest;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public bool IsWhite => R == 255 && G == 255 && B == 255;

    public int DistanceTo(Rgb o) =>
        (R - o.R) * (R - o.R) + (G - o.G) * (G - o.G) + (B - o.B) * (B - o.B);

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    /// <summary>Parses #RRGGBB or #AARRGGBB. Returns null for fully transparent.</summary>
    public static Rgb? Parse(string text)
    {
        string s = text.Trim();
        if (!s.StartsWith('#') || (s.Length != 7 && s.Length != 9))
            throw new NotSupportedException($"Color \"{text}\" is not a plain RGB color.");
        int offset = s.Length == 9 ? 3 : 1;
        if (s.Length == 9 && byte.Parse(s.AsSpan(1, 2), NumberStyles.HexNumber) == 0) return null;
        return new Rgb(
            byte.Parse(s.AsSpan(offset, 2), NumberStyles.HexNumber),
            byte.Parse(s.AsSpan(offset + 2, 2), NumberStyles.HexNumber),
            byte.Parse(s.AsSpan(offset + 4, 2), NumberStyles.HexNumber));
    }
}

/// <summary>A 2D transform in XPS order: m11, m12, m21, m22, dx, dy.</summary>
public readonly record struct Affine(double M11, double M12, double M21, double M22, double Dx, double Dy)
{
    public static readonly Affine Identity = new(1, 0, 0, 1, 0, 0);

    public (double X, double Y) Apply(double x, double y) =>
        (x * M11 + y * M21 + Dx, x * M12 + y * M22 + Dy);

    /// <summary>This transform first, then <paramref name="outer"/>.</summary>
    public Affine Then(Affine outer) => new(
        M11 * outer.M11 + M12 * outer.M21, M11 * outer.M12 + M12 * outer.M22,
        M21 * outer.M11 + M22 * outer.M21, M21 * outer.M12 + M22 * outer.M22,
        Dx * outer.M11 + Dy * outer.M21 + outer.Dx, Dx * outer.M12 + Dy * outer.M22 + outer.Dy);

    public static Affine Parse(string text)
    {
        double[] v = text.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                         .Select(p => double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        if (v.Length != 6) throw new InvalidDataException($"Bad transform \"{text}\".");
        return new Affine(v[0], v[1], v[2], v[3], v[4], v[5]);
    }
}

public sealed class Subpath
{
    public List<(double X, double Y)> Points { get; } = [];
    public bool Closed { get; set; }
}

/// <summary>One drawn shape, already flattened to straight segments, in page units (1/96 inch).</summary>
public sealed class Shape
{
    public List<Subpath> Subpaths { get; init; } = [];
    public bool EvenOdd { get; init; }
    public Rgb? Fill { get; init; }
    public Rgb? Stroke { get; init; }
}

public sealed class XpsPage
{
    public const double UnitsPerInch = 96.0;
    public double Width { get; init; }
    public double Height { get; init; }
    public List<Shape> Shapes { get; } = [];
    public List<string> Warnings { get; } = [];
}

public static class XpsReader
{
    public static XpsPage Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var pages = zip.Entries
            .Where(e => e.FullName.EndsWith(".fpage", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase).ToList();
        if (pages.Count == 0) throw new InvalidDataException("No page found. Is this an XPS file?");

        XElement root = Load(pages[0]);
        var page = new XpsPage
        {
            Width = Number(root.Attribute("Width")?.Value ?? "0"),
            Height = Number(root.Attribute("Height")?.Value ?? "0"),
        };
        if (pages.Count > 1) page.Warnings.Add($"The file has {pages.Count} pages. Only the first was used.");

        var reader = new PageReader(zip, pages[0].FullName, page);
        reader.LoadResources(root);
        reader.Walk(root, Affine.Identity);
        reader.Finish();
        return page;
    }

    static XElement Load(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        return XDocument.Load(stream).Root ?? throw new InvalidDataException($"{entry.FullName} is empty.");
    }

    static double Number(string s) => double.Parse(s, CultureInfo.InvariantCulture);

    sealed class PageReader(ZipArchive zip, string pagePath, XpsPage page)
    {
        readonly Dictionary<string, XElement> _resources = [];
        int _textRuns, _fancyFills;

        public void LoadResources(XElement owner)
        {
            foreach (var holder in owner.Elements().Where(e => e.Name.LocalName.EndsWith(".Resources")))
                foreach (var dict in holder.Elements().Where(e => e.Name.LocalName == "ResourceDictionary"))
                {
                    XElement content = dict;
                    if (dict.Attribute("Source")?.Value is string source)
                    {
                        string full = source.StartsWith('/')
                            ? source.TrimStart('/')
                            : (Path.GetDirectoryName(pagePath)?.Replace('\\', '/') + "/" + source);
                        var entry = zip.Entries.FirstOrDefault(
                                        e => string.Equals(e.FullName, full, StringComparison.OrdinalIgnoreCase))
                                    ?? throw new InvalidDataException($"Missing part {source}.");
                        content = Load(entry);
                    }
                    foreach (var item in content.Elements())
                        if (item.Attributes().FirstOrDefault(a => a.Name.LocalName == "Key")?.Value is string key)
                            _resources[key] = item;
                }
        }

        public void Walk(XElement element, Affine toPage)
        {
            foreach (var child in element.Elements())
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

        public void Finish()
        {
            if (_textRuns > 0)
                page.Warnings.Add($"{_textRuns} piece(s) of text were skipped. Convert text to curves before printing.");
            if (_fancyFills > 0)
                page.Warnings.Add($"{_fancyFills} shape(s) with a picture or gradient fill were skipped.");
        }

        void ReadPath(XElement path, Affine toPage)
        {
            if (path.Attribute("Opacity")?.Value is string opacity && Number(opacity) == 0) return;

            Affine transform = Transform(path).Then(toPage);
            Rgb? fill = Brush(path, "Fill"), stroke = Brush(path, "Stroke");
            if (fill is null && stroke is null) return;

            string? data = path.Attribute("Data")?.Value;
            bool evenOdd = true;
            if (data is null || data.StartsWith('{'))
            {
                XElement geometry = data is null
                    ? path.Elements().FirstOrDefault(e => e.Name.LocalName == "Path.Data")?.Elements().FirstOrDefault()
                      ?? throw new InvalidDataException("A shape has no outline data.")
                    : Resource(data);
                data = geometry.Attribute("Figures")?.Value
                       ?? throw new NotSupportedException("This kind of shape description is not supported yet.");
                evenOdd = geometry.Attribute("FillRule")?.Value != "NonZero";
                if (geometry.Attribute("Transform")?.Value is string own)
                    transform = Affine.Parse(own).Then(transform);
                data = (evenOdd ? "F0 " : "F1 ") + data;
            }

            var subpaths = GeometryParser.Parse(data, transform, out evenOdd);
            if (subpaths.Count > 0)
                page.Shapes.Add(new Shape { Subpaths = subpaths, EvenOdd = evenOdd, Fill = fill, Stroke = stroke });
        }

        Rgb? Brush(XElement path, string property)
        {
            string? value = path.Attribute(property)?.Value;
            if (value is null)
            {
                var holder = path.Elements().FirstOrDefault(e => e.Name.LocalName == "Path." + property);
                if (holder is null) return null;
                return SolidColor(holder.Elements().First());
            }
            return value.StartsWith('{') ? SolidColor(Resource(value)) : Rgb.Parse(value);
        }

        Rgb? SolidColor(XElement brush)
        {
            if (brush.Name.LocalName != "SolidColorBrush") { _fancyFills++; return null; }
            return Rgb.Parse(brush.Attribute("Color")?.Value ?? "#00000000");
        }

        XElement Resource(string reference)
        {
            string key = reference.Trim('{', '}').Replace("StaticResource", "").Trim();
            return _resources.TryGetValue(key, out var found)
                ? found
                : throw new InvalidDataException($"Missing resource \"{key}\".");
        }

        static Affine Transform(XElement element)
        {
            if (element.Attribute("RenderTransform")?.Value is string text) return Affine.Parse(text);
            var matrix = element.Elements()
                .FirstOrDefault(e => e.Name.LocalName.EndsWith(".RenderTransform"))?.Elements().FirstOrDefault()
                ?.Attribute("Matrix")?.Value;
            return matrix is null ? Affine.Identity : Affine.Parse(matrix);
        }
    }
}

/// <summary>Parses XPS "abbreviated geometry" (M, L, H, V, C, Q, S, Z) into straight segments.</summary>
public static class GeometryParser
{
    const double CurveStep = 0.5;       // page units per segment when flattening curves (about 0.13 mm)

    public static List<Subpath> Parse(string data, Affine toPage, out bool evenOdd)
    {
        evenOdd = true;
        var result = new List<Subpath>();
        Subpath? current = null;
        double x = 0, y = 0, startX = 0, startY = 0, lastCtrlX = 0, lastCtrlY = 0;
        char command = ' ';
        bool lastWasCubic = false;
        int i = 0;

        void Emit(double px, double py)
        {
            var p = toPage.Apply(px, py);
            current ??= Begin(startX, startY);
            if (current.Points.Count == 0 || current.Points[^1] != p) current.Points.Add(p);
        }
        Subpath Begin(double px, double py)
        {
            var sub = new Subpath();
            sub.Points.Add(toPage.Apply(px, py));
            result.Add(sub);
            return sub;
        }
        void Curve(double x1, double y1, double x2, double y2, double x3, double y3)
        {
            double length = Dist(x, y, x1, y1) + Dist(x1, y1, x2, y2) + Dist(x2, y2, x3, y3);
            var s = toPage.Apply(0, 0); var u = toPage.Apply(1, 0);
            double scale = Math.Max(Dist(s.X, s.Y, u.X, u.Y), 1e-6);
            int steps = Math.Clamp((int)Math.Ceiling(length * scale / CurveStep), 2, 500);
            double x0 = x, y0 = y;
            for (int k = 1; k <= steps; k++)
            {
                double t = (double)k / steps, m = 1 - t;
                Emit(m * m * m * x0 + 3 * m * m * t * x1 + 3 * m * t * t * x2 + t * t * t * x3,
                     m * m * m * y0 + 3 * m * m * t * y1 + 3 * m * t * t * y2 + t * t * t * y3);
            }
            lastCtrlX = x2; lastCtrlY = y2; x = x3; y = y3;
        }

        while (true)
        {
            SkipSeparators(data, ref i);
            if (i >= data.Length) break;

            char c = data[i];
            if (char.IsLetter(c) && c != 'e' && c != 'E')
            {
                i++;
                if (c == 'F')
                {
                    SkipSeparators(data, ref i);
                    evenOdd = data[i++] == '0';
                    continue;
                }
                command = c;
                if (c is 'Z' or 'z')
                {
                    if (current is not null) current.Closed = true;
                    x = startX; y = startY; current = null;
                    lastWasCubic = false;
                }
                continue;
            }

            bool relative = char.IsLower(command);
            double bx = relative ? x : 0, by = relative ? y : 0;
            bool cubic = false;
            switch (char.ToUpperInvariant(command))
            {
                case 'M':
                    x = bx + Read(data, ref i); y = by + Read(data, ref i);
                    startX = x; startY = y;
                    current = Begin(x, y);
                    command = relative ? 'l' : 'L';         // further pairs are lines
                    break;
                case 'L':
                    x = bx + Read(data, ref i); y = by + Read(data, ref i);
                    Emit(x, y);
                    break;
                case 'H':
                    x = bx + Read(data, ref i);
                    Emit(x, y);
                    break;
                case 'V':
                    y = by + Read(data, ref i);
                    Emit(x, y);
                    break;
                case 'C':
                {
                    double x1 = bx + Read(data, ref i), y1 = by + Read(data, ref i);
                    double x2 = bx + Read(data, ref i), y2 = by + Read(data, ref i);
                    double x3 = bx + Read(data, ref i), y3 = by + Read(data, ref i);
                    Curve(x1, y1, x2, y2, x3, y3);
                    cubic = true;
                    break;
                }
                case 'S':
                {
                    double x1 = lastWasCubic ? 2 * x - lastCtrlX : x, y1 = lastWasCubic ? 2 * y - lastCtrlY : y;
                    double x2 = bx + Read(data, ref i), y2 = by + Read(data, ref i);
                    double x3 = bx + Read(data, ref i), y3 = by + Read(data, ref i);
                    Curve(x1, y1, x2, y2, x3, y3);
                    cubic = true;
                    break;
                }
                case 'Q':
                {
                    double qx = bx + Read(data, ref i), qy = by + Read(data, ref i);
                    double x3 = bx + Read(data, ref i), y3 = by + Read(data, ref i);
                    Curve(x + 2.0 / 3 * (qx - x), y + 2.0 / 3 * (qy - y),
                          x3 + 2.0 / 3 * (qx - x3), y3 + 2.0 / 3 * (qy - y3), x3, y3);
                    break;
                }
                case 'A':
                    throw new NotSupportedException("Arc segments are not supported yet.");
                default:
                    throw new InvalidDataException($"Unexpected \"{c}\" in a shape outline.");
            }
            lastWasCubic = cubic;
        }

        result.RemoveAll(s => s.Points.Count < 2);
        return result;
    }

    static double Dist(double x1, double y1, double x2, double y2) =>
        Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));

    static void SkipSeparators(string s, ref int i)
    {
        while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == ',')) i++;
    }

    static double Read(string s, ref int i)
    {
        SkipSeparators(s, ref i);
        int start = i;
        if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
        while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
        if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
        {
            i++;
            if (i < s.Length && (s[i] == '-' || s[i] == '+')) i++;
            while (i < s.Length && char.IsDigit(s[i])) i++;
        }
        if (i == start) throw new InvalidDataException("A shape outline is damaged (number expected).");
        return double.Parse(s.AsSpan(start, i - start), CultureInfo.InvariantCulture);
    }
}
