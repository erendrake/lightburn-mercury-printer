namespace MercuryLaser.Xps;

/// <summary>The first page of an XPS printout.</summary>
public sealed class XpsPage
{
    public const double UnitsPerInch = 96.0;

    public double Width { get; init; }
    public double Height { get; init; }
    public List<XpsShape> Shapes { get; } = [];

    /// <summary>Things the reader skipped, in plain words.</summary>
    public List<string> Warnings { get; } = [];
}
