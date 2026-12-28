using System.Text.Json;
using System.Text.Json.Serialization;

namespace LoRaP2P.Monitor;

internal sealed class MonitorSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        RespectNullableAnnotations = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public MonitorHat Hat { get; init; }
    public int DwellMilliseconds { get; init; } = 2_000;
    public Rfm9xScanSettings Adafruit { get; init; } = new();
    public WaveshareScanSettings Waveshare { get; init; } = new();

    public static async Task<MonitorSettings> LoadAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var settings = await JsonSerializer.DeserializeAsync<MonitorSettings>(stream, JsonOptions, cancellationToken)
            ?? throw new JsonException("Expected a monitor configuration object.");
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(settings.DwellMilliseconds, nameof(DwellMilliseconds));
        return settings;
    }
}