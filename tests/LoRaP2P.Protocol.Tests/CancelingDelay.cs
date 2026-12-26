namespace LoRaP2P.Protocol.Tests;

internal sealed class CancelingDelay(CancellationTokenSource cancellation) : IP2pDelay
{
    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        cancellation.Cancel();
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}