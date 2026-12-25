namespace LoRaP2P.Radio;

public interface ILoraRadio : IAsyncDisposable
{
    Task<TransmitResult> TransmitAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default);

    Task<ReceivedPacket?> ReceiveSingleAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
}