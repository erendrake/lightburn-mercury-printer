using MercuryLaser.Configuration;
using MercuryLaser.Conversion;
using MercuryLaser.LightBurn;
using MercuryLaser.Xps;

namespace MercuryLaser.Workflow;

/// <summary>Turns a drawing file into a laser job, whichever kind of file it is.</summary>
public static class DrawingConverter
{
    /// <summary>
    /// Converts a file, choosing the reader by its extension: a LightBurn project
    /// (.lbrn2) or an XPS printout (.oxps / .xps).
    /// </summary>
    /// <param name="units">The units LightBurn shows speeds and sizes in, for the report. Null means mm/s and mm.</param>
    /// <param name="page">
    /// For a LightBurn file, the page to send, counting from 0. Null means the page that was
    /// showing in LightBurn when the file was saved. Not used for printouts.
    /// </param>
    public static LaserJob ConvertFile(LaserSettings settings, string path, DisplayUnits? units = null, int? page = null)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        return extension switch
        {
            ".lbrn2" or ".lbrn" => LightBurnConverter.Convert(
                settings, LbrnReader.Read(path, page), Path.GetFileNameWithoutExtension(path), units),
            ".oxps" or ".xps" => XpsConverter.Convert(settings, XpsReader.Read(path)),
            _ => throw new NotSupportedException(
                $"Don't know how to read \"{extension}\" files. Use a LightBurn .lbrn2 file or an XPS printout."),
        };
    }
}
