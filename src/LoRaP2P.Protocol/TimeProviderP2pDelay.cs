namespace LoRaP2P.Protocol;

public sealed class TimeProviderP2pDelay : IP2pDelay
{
    private readonly TimeProvider timeProvider;

    public TimeProviderP2pDelay(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        this.timeProvider = timeProvider;
    }

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        Task.Delay(delay, this.timeProvider, cancellationToken);
}