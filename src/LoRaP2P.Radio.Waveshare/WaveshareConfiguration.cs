namespace LoRaP2P.Radio.Waveshare;

public sealed record WaveshareConfiguration
{
    public const byte DefaultChannel = 18;
    public const byte MinimumEu868Channel = 13;
    public const byte MaximumEu868Channel = 19;
    public const double FrequencyMhz = 868.125;
    public const int AirRateBitsPerSecond = 2_400;

    public static int GetFrequencyHertz(byte channel)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(channel, MinimumEu868Channel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channel, MaximumEu868Channel);
        return 850_125_000 + channel * 1_000_000;
    }

    public string PortName { get; init; } = "/dev/serial0";
    public int OutputPowerDbm { get; init; } = 10;
    public bool PacketRssiEnabled { get; init; } = true;
    public byte NetworkId { get; init; }
    public ushort Address { get; init; }
    public ushort EncryptionKey { get; init; }

    internal byte PowerRegister => this.OutputPowerDbm switch
    {
        10 => 0x03,
        13 => 0x02,
        _ => throw new ArgumentOutOfRangeException(nameof(this.OutputPowerDbm), "Waveshare power must be 10 or 13 dBm.")
    };

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(this.PortName);
        _ = this.PowerRegister;
    }
}
