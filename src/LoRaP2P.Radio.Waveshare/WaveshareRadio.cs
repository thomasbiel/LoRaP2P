using System.Text;

namespace LoRaP2P.Radio.Waveshare;

public sealed class WaveshareRadio : ILoraRadio
{
    private const byte ReadRegisters = 0xC1;
    private const byte WriteTemporaryRegisters = 0xC2;
    private const byte ChannelAddress = 0x05;
    private const byte LastReadableRegister = 0x06;
    private const byte ListenBeforeTalkEnabled = 0x10;
    private const byte PacketRssiEnabled = 0x80;
    private static readonly TimeSpan UartTimeout = TimeSpan.FromSeconds(2);
    private static readonly int[] AirRates = [300, 1_200, 2_400, 4_800, 9_600, 19_200, 38_400, 62_500];
    private readonly IWaveshareUart uart;
    private readonly SemaphoreSlim operation = new(1, 1);
    private readonly WaveshareFraming framing = new();
    private readonly byte[] incoming = new byte[240];
    private readonly TimeProvider timeProvider;
    private int offset;
    private int count;
    private byte[]? payloadAwaitingRssi;
    private long? lastTransmission;
    private TimeSpan transmitInterval;
    private int airRateBitsPerSecond = WaveshareConfiguration.AirRateBitsPerSecond;
    private bool configured;
    private bool disposed;

    public WaveshareRadio(WaveshareConfiguration configuration)
        : this(configuration, OpenUart(configuration), TimeProvider.System)
    {
    }

    internal WaveshareRadio(WaveshareConfiguration configuration, IWaveshareUart uart, TimeProvider timeProvider)
    {
        this.Configuration = configuration;
        this.uart = uart;
        this.timeProvider = timeProvider;
    }

    public static TimeSpan MaximumListenBeforeTalkDelay { get; } = TimeSpan.FromSeconds(2);

    public static ReadOnlySpan<int> SupportedAirRatesBitsPerSecond => AirRates;

    public WaveshareConfiguration Configuration { get; }

    public Task<byte> ProbeAsync(CancellationToken cancellationToken = default) =>
        this.InConfigurationModeAsync(async token =>
        {
            var channel = await this.ExchangeAsync([ReadRegisters, ChannelAddress, 1], 1, token).ConfigureAwait(false);
            if (channel[0] > 83)
            {
                throw new IOException("The Waveshare HAT returned an invalid channel.");
            }

            return channel[0];
        }, cancellationToken);

    public Task<string?> ReadFirmwareVersionAsync(CancellationToken cancellationToken = default) =>
        this.ReadAtValueAsync("FWCODE", static ch => char.IsAsciiDigit(ch) || ch == '-', cancellationToken);

    public Task<string?> ReadModuleModelAsync(CancellationToken cancellationToken = default) =>
        this.ReadAtValueAsync("DEVTYPE", static ch => char.IsAsciiLetterOrDigit(ch) || ch == '-', cancellationToken);

    public Task ConfigureAsync(CancellationToken cancellationToken = default) =>
        this.ConfigureAsync(WaveshareConfiguration.DefaultChannel, WaveshareConfiguration.AirRateBitsPerSecond, cancellationToken);

    public Task ConfigureAsync(byte channel, int airRateBitsPerSecond, CancellationToken cancellationToken = default)
    {
        _ = WaveshareConfiguration.GetFrequencyHertz(channel);
        var airRate = SupportedAirRatesBitsPerSecond.IndexOf(airRateBitsPerSecond);
        ArgumentOutOfRangeException.ThrowIfNegative(airRate, nameof(airRateBitsPerSecond));

        return this.InConfigurationModeAsync(async token =>
        {
            // UART 9600 8N1, 240-byte packets, and transparent mode.
            var mode = this.Configuration.PacketRssiEnabled
                ? (byte)(ListenBeforeTalkEnabled | PacketRssiEnabled)
                : ListenBeforeTalkEnabled;
            byte[] profile =
            [
                (byte)(this.Configuration.Address >> 8),
                (byte)this.Configuration.Address,
                this.Configuration.NetworkId,
                (byte)(0x60 | airRate),
                this.Configuration.PowerRegister,
                channel,
                mode,
                (byte)(this.Configuration.EncryptionKey >> 8),
                (byte)this.Configuration.EncryptionKey
            ];
            var reply = await this.ExchangeAsync([WriteTemporaryRegisters, 0x00, 9, .. profile], 9, token).ConfigureAwait(false);
            if (!reply.AsSpan().SequenceEqual(profile))
            {
                throw new IOException("The Waveshare HAT did not apply the requested profile.");
            }

            // The module key (registers 0x07/0x08) is write-only and reads back as zero.
            var readback = await this.ExchangeAsync([ReadRegisters, 0x00, 7], 7, token).ConfigureAwait(false);
            if (!readback.AsSpan().SequenceEqual(profile.AsSpan(0, 7)))
            {
                throw new IOException("The Waveshare HAT profile readback did not match.");
            }

            this.airRateBitsPerSecond = airRateBitsPerSecond;
            return true;
        }, cancellationToken, markConfigured: true);
    }

    public async Task<IReadOnlyDictionary<byte, byte>> ReadRegistersAsync(
        byte address, int count, CancellationToken cancellationToken = default)
    {
        if (address > LastReadableRegister || count <= 0 || count > LastReadableRegister - address + 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "Waveshare readable registers are 0x00 through 0x06.");
        }

        var values = await this.InConfigurationModeAsync(
            token => this.ExchangeAsync([ReadRegisters, address, (byte)count], count, token),
            cancellationToken).ConfigureAwait(false);
        var registers = new Dictionary<byte, byte>(count);
        for (var index = 0; index < values.Length; index++)
        {
            registers.Add((byte)(address + index), values[index]);
        }

        return registers;
    }

    public async Task<TransmitResult> TransmitAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        var wire = WaveshareFraming.Encode(payload.Span);
        await this.operation.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            this.RequireConfigured();
            if (this.lastTransmission is { } previous)
            {
                var remaining = this.transmitInterval - this.timeProvider.GetElapsedTime(previous);
                if (remaining > TimeSpan.Zero)
                {
                    await Task.Delay(remaining, this.timeProvider, cancellationToken).ConfigureAwait(false);
                }
            }

            // Budget conservatively for module framing, UART transfer, and RF overhead.
            // UART has no TX-done signal, so this budget is not reported as airtime.
            var transmitBudget = 0.25 + 2.0 * wire.Length * 8 / this.airRateBitsPerSecond;
            // LBT can defer the start of RF transmission after the UART write.
            this.transmitInterval = MaximumListenBeforeTalkDelay + TimeSpan.FromSeconds(100 * transmitBudget);
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(UartTimeout);
                await this.uart.Stream.WriteAsync(wire, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Timed out writing the Waveshare UART.");
            }
            finally
            {
                // A failed or cancelled write can already have passed bytes to the HAT.
                this.lastTransmission = this.timeProvider.GetTimestamp();
            }

            return new TransmitResult(null, this.timeProvider.GetUtcNow());
        }
        finally
        {
            this.operation.Release();
        }
    }

    public async Task<ReceivedPacket?> ReceiveSingleAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        await this.operation.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            this.RequireConfigured();
            using var receiveTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            receiveTimeout.CancelAfter(timeout);
            try
            {
                while (true)
                {
                    receiveTimeout.Token.ThrowIfCancellationRequested();
                    while (this.offset < this.count)
                    {
                        var value = this.incoming[this.offset++];
                        if (this.payloadAwaitingRssi is { } receivedPayload)
                        {
                            this.payloadAwaitingRssi = null;
                            return new ReceivedPacket(receivedPayload, null, value - 256, null);
                        }

                        if (this.framing.Append(value) is { } payload)
                        {
                            if (!this.Configuration.PacketRssiEnabled)
                            {
                                return new ReceivedPacket(payload, null, null, null);
                            }

                            // The module can deliver the RSSI byte in a separate UART read.
                            this.payloadAwaitingRssi = payload;
                        }
                    }

                    this.count = await this.uart.Stream.ReadAsync(this.incoming, receiveTimeout.Token).ConfigureAwait(false);
                    this.offset = 0;
                    if (this.count == 0)
                    {
                        throw new IOException("The Waveshare UART closed during reception.");
                    }
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }
        finally
        {
            this.operation.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        if (!this.disposed)
        {
            this.disposed = true;
            this.operation.Dispose();
            this.uart.Dispose();
        }

        return ValueTask.CompletedTask;
    }

    private Task<string?> ReadAtValueAsync(
        string field, Func<char, bool> isValidValueCharacter, CancellationToken cancellationToken) =>
        this.InConfigurationModeAsync(async token =>
        {
            // Verify that the module is in configuration mode before sending an AT query.
            await this.ExchangeAsync([ReadRegisters, ChannelAddress, 1], 1, token).ConfigureAwait(false);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(UartTimeout);
            var prefix = field + "=";
            var response = new byte[64];
            var length = 0;
            try
            {
                var request = Encoding.ASCII.GetBytes($"AT+{prefix}?");
                await this.uart.Stream.WriteAsync(request, timeout.Token).ConfigureAwait(false);
                while (length < response.Length)
                {
                    var bytesRead = await this.uart.Stream.ReadAsync(response.AsMemory(length), timeout.Token).ConfigureAwait(false);
                    if (bytesRead == 0)
                    {
                        throw new IOException($"The Waveshare UART closed during the {field} query.");
                    }

                    length += bytesRead;
                    if (response[length - 1] == (byte)'\n' && response.AsSpan(0, length).Contains((byte)'='))
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // Older firmware may send a response without a line terminator or no response at all.
            }

            var text = Encoding.ASCII.GetString(response, 0, length);
            foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith(prefix, StringComparison.Ordinal))
                {
                    var value = line[prefix.Length..];
                    if (value.Length > 0 && value.All(isValidValueCharacter))
                    {
                        return value;
                    }
                }
            }

            return null;
        }, cancellationToken);

    private async Task<T> InConfigurationModeAsync<T>(
        Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken, bool markConfigured = false)
    {
        await this.operation.WaitAsync(cancellationToken).ConfigureAwait(false);
        var restoreNormal = this.configured && !markConfigured;
        this.configured = false;
        try
        {
            await this.uart.SetConfigurationModeAsync(true, cancellationToken).ConfigureAwait(false);
            this.framing.Reset();
            this.payloadAwaitingRssi = null;
            this.offset = this.count = 0;
            this.uart.DiscardInput();
            var result = await action(cancellationToken).ConfigureAwait(false);
            restoreNormal |= markConfigured;
            return result;
        }
        finally
        {
            try
            {
                if (restoreNormal)
                {
                    await this.uart.SetConfigurationModeAsync(false, CancellationToken.None).ConfigureAwait(false);
                    this.configured = true;
                }
            }
            finally
            {
                this.operation.Release();
            }
        }
    }

    private async Task<byte[]> ExchangeAsync(byte[] request, int count, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(UartTimeout);
        var reply = new byte[3 + count];
        try
        {
            await this.uart.Stream.WriteAsync(request, timeout.Token).ConfigureAwait(false);
            await this.uart.Stream.ReadExactlyAsync(reply.AsMemory(0, 3), timeout.Token).ConfigureAwait(false);
            if (reply[0] != ReadRegisters || reply[1] != request[1] || reply[2] != count)
            {
                throw new IOException("Unexpected Waveshare UART register response.");
            }

            await this.uart.Stream.ReadExactlyAsync(reply.AsMemory(3), timeout.Token).ConfigureAwait(false);
            return reply[3..];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The Waveshare HAT did not respond. Check UART access, jumper B, and remove both M0/M1 jumpers.");
        }
    }

    private static WaveshareUart OpenUart(WaveshareConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        configuration.Validate();
        return new WaveshareUart(configuration.PortName);
    }

    private void RequireConfigured()
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        if (!this.configured)
        {
            throw new InvalidOperationException("The Waveshare HAT needs configuration. Run reset to reapply its profile.");
        }
    }
}
