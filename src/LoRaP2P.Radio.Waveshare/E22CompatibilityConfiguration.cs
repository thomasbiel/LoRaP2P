namespace LoRaP2P.Radio.Waveshare;

public sealed record E22CompatibilityConfiguration
{
    public byte NetworkId { get; init; }

    public ushort Address { get; init; }

    public ushort EncryptionKey { get; init; }
}
