using LoRaP2P.Radio;

namespace LoRaP2P.Protocol.Tests;

internal sealed class ScriptedLoraRadio : ILoraRadio
{
    private readonly Queue<Func<TimeSpan, CancellationToken, Task<ReceivedPacket?>>> receptions = [];

    public List<byte[]> Transmissions { get; } = [];

    public List<TimeSpan> ReceiveTimeouts { get; } = [];

    public Func<ReadOnlyMemory<byte>, CancellationToken, Task<TransmitResult>>? TransmitHandler { get; set; }

    public void EnqueuePacket(ReceivedPacket packet, Action? after = null) =>
        this.receptions.Enqueue(
            (_, _) =>
            {
                after?.Invoke();
                return Task.FromResult<ReceivedPacket?>(packet);
            });

    public void EnqueueTimeout(Action? after = null) =>
        this.receptions.Enqueue(
            (_, _) =>
            {
                after?.Invoke();
                return Task.FromResult<ReceivedPacket?>(null);
            });

    public Task<TransmitResult> TransmitAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken = default)
    {
        this.Transmissions.Add(payload.ToArray());
        return this.TransmitHandler?.Invoke(payload, cancellationToken) ??
               Task.FromResult(new TransmitResult(TimeSpan.FromMilliseconds(12), DateTimeOffset.UnixEpoch));
    }

    public Task<ReceivedPacket?> ReceiveSingleAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        this.ReceiveTimeouts.Add(timeout);
        if (this.receptions.TryDequeue(out var reception))
        {
            return reception(timeout, cancellationToken);
        }

        return WaitForCancellationAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static async Task<ReceivedPacket?> WaitForCancellationAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return null;
    }
}