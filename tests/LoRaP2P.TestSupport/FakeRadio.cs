using LoRaP2P.Radio;

namespace LoRaP2P.TestSupport;

public class FakeRadio : ILoraRadio
{
    private readonly Queue<(ReceivedPacket Packet, Action? After)> receivedPackets = [];

    public byte[]? TransmittedPayload { get; private set; }

    public List<byte[]> TransmittedPayloads { get; } = [];

    public TimeSpan? ReceiveTimeout { get; private set; }

    public Task<TransmitResult> TransmitAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        this.TransmittedPayload = payload.ToArray();
        this.TransmittedPayloads.Add(this.TransmittedPayload);
        this.OnTransmit(payload.Span);
        return Task.FromResult(new TransmitResult(TimeSpan.FromMilliseconds(10), DateTimeOffset.UtcNow));
    }

    public Task<ReceivedPacket?> ReceiveSingleAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        this.ReceiveTimeout = timeout;
        if (this.receivedPackets.TryDequeue(out var reception))
        {
            reception.After?.Invoke();
            return Task.FromResult<ReceivedPacket?>(reception.Packet);
        }

        return Task.FromResult<ReceivedPacket?>(null);
    }

    public void QueueReceivedPacket(ReceivedPacket packet, Action? after = null) => this.receivedPackets.Enqueue((packet, after));

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    protected virtual void OnTransmit(ReadOnlySpan<byte> payload)
    {
    }
}
