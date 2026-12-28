using LoRaP2P.Radio.Waveshare;

namespace LoRaP2P.Monitor;

internal sealed record WaveshareCaptureProfile(
    byte Channel,
    int AirRateBitsPerSecond,
    byte NetworkId,
    ushort Address,
    bool PacketRssiEnabled) : CaptureProfile(MonitorHat.WaveshareSx1262, WaveshareConfiguration.GetFrequencyHertz(Channel));