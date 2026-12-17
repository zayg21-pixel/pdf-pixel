using System.Text.Json.Serialization;

namespace PdfPixel.Gold.Manifest;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(GoldManifest))]
internal partial class GoldJsonContext : JsonSerializerContext
{
}
