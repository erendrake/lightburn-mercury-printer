using System.Text.Json.Serialization;

namespace MercuryLaser.MaterialTests;

/// <summary>What changes from one row, or one column, of a material test to the next.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MaterialTestParam>))]
public enum MaterialTestParam
{
    Speed,
    Power,
    Passes,
}
