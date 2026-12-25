namespace LoRaP2P.Radio.Waveshare;

internal interface IWaveshareUart : IDisposable
{
    Stream Stream { get; }
    Task SetConfigurationModeAsync(bool enabled, CancellationToken cancellationToken);
    void DiscardInput();
}