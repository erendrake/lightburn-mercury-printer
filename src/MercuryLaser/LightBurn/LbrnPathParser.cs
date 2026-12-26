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

    // "c0x<n>c0y<n>" is the handle leaving the point, "c1x<n>c1y<n>" the one arriving. LightBurn
    // leaves out a number that is 0, so any part can be missing. Corners carry "c0x1" and "c1x1",
    // which only a curve would use.
    [GeneratedRegex(@"(c[01][xy])(" + Num + ")")]
    private static partial Regex HandlePartPattern();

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
            Dictionary<string, double> handles = HandlePartPattern().Matches(part)
                .GroupBy(m => m.Groups[1].Value).ToDictionary(same => same.Key, same => Number(same.First().Groups[2].Value));
            result.Add(new LbrnVertex(
                new Point2(Number(point.Groups[1].Value), Number(point.Groups[2].Value)),
                new Point2(handles.GetValueOrDefault("c0x"), handles.GetValueOrDefault("c0y")),
                new Point2(handles.GetValueOrDefault("c1x"), handles.GetValueOrDefault("c1y"))));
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
}
