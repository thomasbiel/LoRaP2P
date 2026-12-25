using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;

namespace LoRaP2P.Console;

internal static class E22InteropProfile
{
    internal const byte SyncWord = 0x54;

    public static void Validate(RadioConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (configuration.SyncWord != SyncWord)
        {
            throw new ArgumentException(
                "E22Compatibility requires SyncWord 84 (0x54). The E22-900T22S uses SX1262 sync word 0x5444; SX1276 sync word 0x34 can receive E22 frames but the E22 ignores RFM95 transmissions with 0x34.");
        }

        if (configuration.FrequencyHertz != 868_125_000)
        {
            throw new ArgumentException("E22Compatibility requires FrequencyHertz 868125000 for E22 channel 18.");
        }

        if (configuration.SpreadingFactor != SpreadingFactor.Sf11
            || configuration.Bandwidth != SignalBandwidth.Khz500
            || configuration.CodingRate != CodingRate.FourOfFive)
        {
            throw new ArgumentException(
                "E22Compatibility requires the E22 2.4 kbps profile: SpreadingFactor Sf11, Bandwidth Khz500, and CodingRate FourOfFive.");
        }

        if (configuration.PreambleSymbols < 16)
        {
            throw new ArgumentException("E22Compatibility requires at least 16 preamble symbols.");
        }

        if (!configuration.PayloadCrcEnabled
            || configuration.ImplicitHeader
            || configuration.InvertIq
            || !configuration.LowDataRateOptimize)
        {
            throw new ArgumentException(
                "E22Compatibility requires PayloadCrcEnabled true, ImplicitHeader false, InvertIq false, and LowDataRateOptimize true.");
        }
    }
}
