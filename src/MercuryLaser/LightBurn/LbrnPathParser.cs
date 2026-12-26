using System.Globalization;
using System.Text.RegularExpressions;
using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>
/// Parses the two compact text lists inside a LightBurn Path shape.
/// See docs/lightburn-file-format.md.
/// </summary>
internal static partial class LbrnPathParser
{
    private const string Num = @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?";

    [GeneratedRegex(@"^\s*(" + Num + @")\s+(" + Num + ")")]
    private static partial Regex PointPattern();

    // "c0x<n>c0y<n>" is the handle leaving the point, "c1x<n>c1y<n>" the one arriving.
    // A missing y part is 0. Corners carry "c0x1" and "c1x1", which only a curve would use.
    [GeneratedRegex(@"c0x(" + Num + @")(?:c0y(" + Num + "))?")]
    private static partial Regex HandleOutPattern();

    [GeneratedRegex(@"c1x(" + Num + @")(?:c1y(" + Num + "))?")]
    private static partial Regex HandleInPattern();

    [GeneratedRegex(@"([A-Za-z])(\d+)\s+(\d+)")]
    private static partial Regex PrimitivePattern();

    /// <summary>Parses a VertList: "V x y [handles] V x y [handles] ...".</summary>
    public static List<LbrnVertex> ParseVertices(string text)
    {
        List<LbrnVertex> result = [];
        foreach (string part in text.Split('V', StringSplitOptions.RemoveEmptyEntries))
        {
            Match point = PointPattern().Match(part);
            if (!point.Success) continue;
            result.Add(new LbrnVertex(
                new Point2(Number(point.Groups[1].Value), Number(point.Groups[2].Value)),
                Handle(HandleOutPattern().Match(part)),
                Handle(HandleInPattern().Match(part))));
        }
        return result;
    }

    /// <summary>
    /// Parses a PrimList. <paramref name="vertexCount"/> matters because the shorthand
    /// forms "LineClosed" and "LineOpen" mean "join all the points in order", and the
    /// same list text can be shared by shapes with different numbers of points.
    /// </summary>
    public static List<LbrnPrimitive> ParsePrimitives(string text, int vertexCount)
    {
        string trimmed = text.Trim();
        List<LbrnPrimitive> result = [];
        if (trimmed.StartsWith("LineClosed"))
        {
            for (int i = 0; i < vertexCount; i++) result.Add(new LbrnPrimitive('L', i, (i + 1) % vertexCount));
        }
        else if (trimmed.StartsWith("LineOpen"))
        {
            for (int i = 0; i + 1 < vertexCount; i++) result.Add(new LbrnPrimitive('L', i, i + 1));
        }
        else
        {
            foreach (Match m in PrimitivePattern().Matches(trimmed))
                result.Add(new LbrnPrimitive(m.Groups[1].Value[0],
                                             int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)));
        }
        return result;
    }

    public static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static Point2? Handle(Match match) =>
        match.Success ? new Point2(Number(match.Groups[1].Value), match.Groups[2].Success ? Number(match.Groups[2].Value) : 0) : null;
}
