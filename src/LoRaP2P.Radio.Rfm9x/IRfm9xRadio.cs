namespace LoRaP2P.Radio.Rfm9x;

public interface IRfm9xRadio : ILoraRadio
{
    Task ResetAsync(CancellationToken cancellationToken = default);

    Task<byte> ProbeAsync(CancellationToken cancellationToken = default);

    Task ConfigureAsync(RadioConfiguration configuration, CancellationToken cancellationToken = default);

    Task<ChannelActivityResult> ObserveChannelActivityAsync(TimeSpan duration, CancellationToken cancellationToken = default);

    Task<RadioStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<byte, byte>> ReadRegistersAsync(byte startAddress, int count, CancellationToken cancellationToken = default);
}