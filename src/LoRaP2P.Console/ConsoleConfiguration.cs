using System.Text.Json;
using System.Text.Json.Serialization;
using LoRaP2P.Radio.Rfm9x;
using LoRaP2P.Radio.Waveshare;

namespace LoRaP2P.Console;

internal sealed record ConsoleConfiguration(
    RadioConfiguration? RadioBonnet,
    WaveshareConfiguration? Waveshare,
    E22CompatibilityConfiguration? E22Compatibility = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<ConsoleConfiguration> LoadAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var root = await JsonSerializer.DeserializeAsync<JsonElement>(stream, JsonOptions, cancellationToken);
        var selection = root.Deserialize<HatSelection>(JsonOptions)
            ?? throw new JsonException("Configuration file contains no radio configuration.");
        var e22 = ParseOptional<E22CompatibilityConfiguration>(selection.E22Compatibility, "E22Compatibility");

        return selection.Hat?.ToUpperInvariant() switch
        {
            "ADAFRUITRADIOBONNET" => new(root.Deserialize<RadioConfiguration>(JsonOptions), null, e22),
            "WAVESHARESX1262" => new(null, LoadWaveshare(selection.Waveshare, e22), e22),
            _ => throw new JsonException("Hat must be AdafruitRadioBonnet or WaveshareSx1262.")
        };
    }

    private static WaveshareConfiguration LoadWaveshare(
        JsonElement element,
        E22CompatibilityConfiguration? e22)
    {
        var waveshare = element.ValueKind == JsonValueKind.Undefined
            ? new WaveshareConfiguration()
            : element.Deserialize<WaveshareConfiguration>(JsonOptions)
                ?? throw new JsonException("Waveshare settings must be an object.");
        return e22 is null
            ? waveshare
            : waveshare with
            {
                NetworkId = e22.NetworkId,
                Address = e22.Address,
                EncryptionKey = e22.EncryptionKey
            };
    }

    private static T? ParseOptional<T>(JsonElement element, string name)
        where T : class
    {
        if (element.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException($"{name} must be an object.");
        }

        return element.Deserialize<T>(JsonOptions) ?? throw new JsonException($"{name} must be an object.");
    }

    private sealed record HatSelection
    {
        public string Hat { get; init; } = "AdafruitRadioBonnet";
        public JsonElement Waveshare { get; init; }
        public JsonElement E22Compatibility { get; init; }
    }
}
