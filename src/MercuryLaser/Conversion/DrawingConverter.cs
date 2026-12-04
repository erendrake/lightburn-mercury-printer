using MercuryLaser.Configuration;
using MercuryLaser.LightBurn;
using MercuryLaser.Xps;

namespace MercuryLaser.Conversion;

/// <summary>The one call the apps make: turn a drawing file into a laser job.</summary>
public static class DrawingConverter
{
    /// <summary>
    /// Converts a file, choosing the reader by its extension: a LightBurn project
    /// (.lbrn2) or an XPS printout (.oxps / .xps).
    /// </summary>
    public static LaserJob ConvertFile(LaserSettings settings, string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".lbrn2" or ".lbrn" => LightBurnConverter.Convert(
                settings, LbrnReader.Read(path), Path.GetFileNameWithoutExtension(path)),
            ".oxps" or ".xps" => XpsConverter.Convert(settings, XpsReader.Read(path)),
            _ => throw new NotSupportedException(
                $"Don't know how to read \"{extension}\" files. Use a LightBurn .lbrn2 file or an XPS printout."),
        };
    }
}
