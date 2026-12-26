namespace LoRaP2P.Protocol;

public interface IP2pDelay
{
    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}