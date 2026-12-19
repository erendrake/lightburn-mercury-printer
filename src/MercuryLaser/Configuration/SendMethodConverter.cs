using System.Text.Json;
using System.Text.Json.Serialization;

namespace MercuryLaser.Configuration;

/// <summary>
/// Reads and writes a <see cref="SendMethod"/> as "lpr" or "raw", in either case. Anything
/// else is refused here, once, with words for whoever is editing the file.
/// </summary>
public sealed class SendMethodConverter : JsonConverter<SendMethod>
{
    public override SendMethod Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        string? text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
        return text?.Trim().ToLowerInvariant() switch
        {
            "lpr" => SendMethod.Lpr,
            "raw" => SendMethod.Raw,
            _ => throw new JsonException("sendMethod must be \"lpr\" or \"raw\"."),
        };
    }

    public override void Write(Utf8JsonWriter writer, SendMethod value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value == SendMethod.Raw ? "raw" : "lpr");
}
