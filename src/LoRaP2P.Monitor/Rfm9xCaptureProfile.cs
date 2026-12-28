using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;

namespace LoRaP2P.Monitor;

internal sealed record Rfm9xCaptureProfile(
    double FrequencyHertz,
    int SpreadingFactor,
    int BandwidthHertz,
    CodingRate CodingRate,
    byte SyncWord,
    bool InvertIq,
    ushort PreambleSymbols,
    bool PayloadCrcEnabled,
    bool ImplicitHeader,
    bool LowDataRateOptimize) : CaptureProfile(MonitorHat.AdafruitRadioBonnet, FrequencyHertz)
{
    public static Rfm9xCaptureProfile FromConfiguration(RadioConfiguration configuration) => new(
        configuration.FrequencyHertz,
        (int)configuration.SpreadingFactor,
        (int)configuration.Bandwidth,
        configuration.CodingRate,
        configuration.SyncWord,
        configuration.InvertIq,
        configuration.PreambleSymbols,
        configuration.PayloadCrcEnabled,
        configuration.ImplicitHeader,
        configuration.IsLowDataRateOptimizationEnabled());
}
