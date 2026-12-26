namespace LoRaP2P.Protocol.Tests;

internal sealed class RecordingDelay : IP2pDelay
{
    public List<TimeSpan> Delays { get; } = [];

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        this.Delays.Add(delay);
        return Task.CompletedTask;
    }
}