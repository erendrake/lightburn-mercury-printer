using System.Text.Json.Serialization;

namespace MercuryLaser.MaterialTests;

/// <summary>How each square is made, by LightBurn's names for a layer's mode.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MaterialTestMode>))]
public enum MaterialTestMode
{
    /// <summary>The square's outline, as a cut or a score.</summary>
    Line,

    /// <summary>The square engraved solid.</summary>
    Fill,
}
