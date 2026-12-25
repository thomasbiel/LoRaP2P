namespace LoRaP2P.Radio.Waveshare;

// Adapts a raw-LoRa radio (for example the RFM95 Bonnet) to the air payload format
// used by another E22 module. The WaveShare UART driver adds COBS framing on the
// UART; the E22 adds its own header and XOR obfuscation before transmitting.
public sealed class E22CompatibilityRadio : ILoraRadio
{
    private readonly ILoraRadio inner;
    private readonly E22CompatibilityConfiguration configuration;
    private readonly TimeProvider timeProvider;

    public E22CompatibilityRadio(
        ILoraRadio inner,
        E22CompatibilityConfiguration configuration,
        TimeProvider? timeProvider = null)
    {
        this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
        this.configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<TransmitResult> TransmitAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken = default)
    {
        var uartFrame = WaveshareFraming.Encode(payload.Span);
        var airFrame = E22WireFormat.Encode(uartFrame, this.configuration);
        return await this.inner.TransmitAsync(airFrame, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ReceivedPacket?> ReceiveSingleAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        var started = this.timeProvider.GetTimestamp();
        while (true)
        {
            var remaining = timeout - this.timeProvider.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero)
            {
                return null;
            }

            var packet = await this.inner.ReceiveSingleAsync(remaining, cancellationToken).ConfigureAwait(false);
            if (packet is null)
            {
                return null;
            }

            if (packet.IsCrcValid is false)
            {
                continue;
            }

            if (!E22WireFormat.TryDecode(packet.Payload, this.configuration, out var uartFrame)
                || !WaveshareFraming.TryDecode(uartFrame, out var payload))
            {
                continue;
            }

            return new ReceivedPacket(
                payload,
                packet.IsCrcValid,
                packet.PacketRssiDbm,
                packet.PacketSnrDb);
        }
    }

    public ValueTask DisposeAsync() => this.inner.DisposeAsync();
}
