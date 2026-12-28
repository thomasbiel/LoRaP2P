namespace LoRaP2P.Radio.Waveshare.Tests;

[TestFixture]
internal sealed class WaveshareRadioTests
{
    [Test]
    public async Task ProbeReadsChannelWithoutWritingProfile()
    {
        var uart = new FakeUart();
        await using var radio = new WaveshareRadio(new WaveshareConfiguration(), uart, TimeProvider.System);

        Assert.That(await radio.ProbeAsync(), Is.EqualTo(18));
        Assert.That(uart.Port.Writes, Is.EqualTo(new byte[][] { [0xC1, 0x05, 0x01] }));
        Assert.That(uart.ConfigurationMode, Is.True);
    }

    [TestCase("FWCODE=7453-0-23\r\n", "7453-0-23")]
    [TestCase("=ERR\r\n", null)]
    public async Task FirmwareQueryParsesTheResponseAndRestoresTransmissionMode(string response, string? expected)
    {
        var uart = new FakeUart();
        uart.Port.FirmwareResponse = response;
        await using var radio = new WaveshareRadio(new WaveshareConfiguration(), uart, TimeProvider.System);
        await radio.ConfigureAsync();

        var firmware = await radio.ReadFirmwareVersionAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(firmware, Is.EqualTo(expected));
            Assert.That(uart.Port.Writes[^2], Is.EqualTo(new byte[] { 0xC1, 0x05, 0x01 }));
            Assert.That(uart.Port.Writes[^1], Is.EqualTo([.. "AT+FWCODE=?"u8]));
            Assert.That(uart.ConfigurationMode, Is.False);
        }
    }

    [TestCase("DEVTYPE=E22-900T22S\r\n", "E22-900T22S")]
    [TestCase("=ERR\r\n", null)]
    public async Task ModelQueryParsesTheResponseAndRestoresTransmissionMode(string response, string? expected)
    {
        var uart = new FakeUart();
        uart.Port.ModelResponse = response;
        await using var radio = new WaveshareRadio(new WaveshareConfiguration(), uart, TimeProvider.System);
        await radio.ConfigureAsync();

        var model = await radio.ReadModuleModelAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(model, Is.EqualTo(expected));
            Assert.That(uart.Port.Writes[^2], Is.EqualTo(new byte[] { 0xC1, 0x05, 0x01 }));
            Assert.That(uart.Port.Writes[^1], Is.EqualTo([.. "AT+DEVTYPE=?"u8]));
            Assert.That(uart.ConfigurationMode, Is.False);
        }
    }

    [Test]
    public async Task ConfigureVerifiesTransparentProfileWithLbtAndTransmitReportsUartOnly()
    {
        var uart = new FakeUart();
        await using var radio = new WaveshareRadio(new WaveshareConfiguration(), uart, TimeProvider.System);

        await radio.ConfigureAsync();
        var result = await radio.TransmitAsync(new byte[] { 0, 0xff, 0, 0x80 });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(uart.Port.Writes[0], Is.EqualTo(new byte[] { 0xC2, 0x00, 0x09, 0x00, 0x00, 0x00, 0x62, 0x03, 0x12, 0x90, 0x00, 0x00 }));
            Assert.That(uart.Port.Writes[1], Is.EqualTo(new byte[] { 0xC1, 0x00, 0x07 }));
            Assert.That(uart.Port.Writes[2], Is.EqualTo(new byte[] { 0, 2, 4, 2, 0xff, 2, 0x80, 0 }));
            Assert.That(uart.ConfigurationMode, Is.False);
            Assert.That(result.TimeOnAir, Is.Null);
        }
    }

    [Test]
    public async Task ConfigureWritesAddressNetworkIdAndEncryptionKey()
    {
        var uart = new FakeUart();
        var configuration = new WaveshareConfiguration
        {
            NetworkId = 0x5A,
            Address = 0x1234,
            EncryptionKey = 0xABCD,
            PacketRssiEnabled = false
        };
        await using var radio = new WaveshareRadio(configuration, uart, TimeProvider.System);

        await radio.ConfigureAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(uart.Port.Writes[0], Is.EqualTo(new byte[]
            {
                0xC2, 0x00, 0x09, 0x12, 0x34, 0x5A, 0x62, 0x03, 0x12, 0x10, 0xAB, 0xCD
            }));
            Assert.That(uart.Port.Writes[1], Is.EqualTo(new byte[] { 0xC1, 0x00, 0x07 }));
        }
    }

    [Test]
    public async Task ReceivePreservesPartialAndBufferedFramesAndTheirRssiAcrossCalls()
    {
        var uart = new FakeUart();
        await using var radio = new WaveshareRadio(new WaveshareConfiguration(), uart, TimeProvider.System);
        await radio.ConfigureAsync();

        uart.Port.Feed([0xff, 0x03, 0x00, 0x02, 0x01]);
        Assert.That(await radio.ReceiveSingleAsync(TimeSpan.FromMilliseconds(50)), Is.Null);

        uart.Port.Feed([0x01, 0x00]);
        Assert.That(await radio.ReceiveSingleAsync(TimeSpan.FromMilliseconds(50)), Is.Null);

        var secondPayload = Enumerable.Range(0, WaveshareFraming.MaximumPayloadLength).Select(value => (byte)value).ToArray();
        uart.Port.Feed([0xB9, .. WaveshareFraming.Encode(secondPayload), 0xC9]);
        var first = await radio.ReceiveSingleAsync(TimeSpan.FromSeconds(1));
        var second = await radio.ReceiveSingleAsync(TimeSpan.FromSeconds(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first?.Payload, Is.EqualTo(new byte[] { 0 }));
            Assert.That(first?.IsCrcValid, Is.Null);
            Assert.That(first?.PacketRssiDbm, Is.EqualTo(-71));
            Assert.That(first?.PacketSnrDb, Is.Null);
            Assert.That(second?.Payload, Is.EqualTo(secondPayload));
            Assert.That(second?.PacketRssiDbm, Is.EqualTo(-55));
        }
    }

    [Test]
    public async Task ReceiveReturnsPayloadWithoutWaitingForRssiWhenDisabled()
    {
        var uart = new FakeUart();
        var configuration = new WaveshareConfiguration { PacketRssiEnabled = false };
        await using var radio = new WaveshareRadio(configuration, uart, TimeProvider.System);
        await radio.ConfigureAsync();

        var payload = new byte[] { 3, 0, 4 };
        uart.Port.Feed(WaveshareFraming.Encode(payload));
        var packet = await radio.ReceiveSingleAsync(TimeSpan.FromSeconds(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(uart.Port.Writes[0], Is.EqualTo(new byte[] { 0xC2, 0x00, 0x09, 0x00, 0x00, 0x00, 0x62, 0x03, 0x12, 0x10, 0x00, 0x00 }));
            Assert.That(packet?.Payload, Is.EqualTo(payload));
            Assert.That(packet?.PacketRssiDbm, Is.Null);
        }
    }

    [Test]
    public async Task ConfigureCanChangeTheChannelAndAirRateWithoutSendingRadioData()
    {
        var uart = new FakeUart();
        await using var radio = new WaveshareRadio(new WaveshareConfiguration(), uart, TimeProvider.System);
        await radio.ConfigureAsync();

        await radio.ConfigureAsync(19, 9_600);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(uart.Port.Writes, Has.Count.EqualTo(4));
            Assert.That(uart.Port.Writes[2], Is.EqualTo(new byte[] { 0xC2, 0x00, 0x09, 0, 0, 0, 0x64, 0x03, 19, 0x90, 0, 0 }));
            Assert.That(uart.Port.Writes[3], Is.EqualTo(new byte[] { 0xC1, 0x00, 0x07 }));
            Assert.That(uart.ConfigurationMode, Is.False);
        }
    }

    [Test]
    public async Task ConfigurationMismatchLeavesTransmissionDisabled()
    {
        var uart = new FakeUart();
        uart.Port.IgnoreTemporaryWrites = true;
        await using var radio = new WaveshareRadio(new WaveshareConfiguration(), uart, TimeProvider.System);

        await Assert.ThrowsAsync<IOException>(() => radio.ConfigureAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => radio.TransmitAsync(new byte[] { 1 }));
        Assert.That(uart.ConfigurationMode, Is.True);
    }

    private sealed class FakeUart : IWaveshareUart
    {
        public FakeStream Port { get; } = new();

        public bool ConfigurationMode
        {
            get => this.Port.ConfigurationMode;
            set => this.Port.ConfigurationMode = value;
        }

        public Stream Stream => this.Port;

        public Task SetConfigurationModeAsync(bool enabled, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            this.ConfigurationMode = enabled;
            return Task.CompletedTask;
        }

        public void DiscardInput() => this.Port.SetLength(0);

        public void Dispose() => this.Port.Dispose();
    }

    private sealed class FakeStream : MemoryStream
    {
        private readonly byte[] registers = [0x00, 0x00, 0x00, 0x62, 0x00, 0x12, 0x00, 0x00, 0x00];

        public List<byte[]> Writes { get; } = [];
        public bool ConfigurationMode { get; set; }
        public bool IgnoreTemporaryWrites { get; set; }
        public string FirmwareResponse { get; set; } = "=ERR\r\n";
        public string ModelResponse { get; set; } = "=ERR\r\n";

        public void Feed(ReadOnlySpan<byte> bytes)
        {
            var position = this.Position;
            this.Position = this.Length;
            base.Write(bytes);
            this.Position = position;
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var bytes = buffer.Span;
            this.Writes.Add([.. bytes]);
            if (this.ConfigurationMode)
            {
                if (bytes.SequenceEqual("AT+FWCODE=?"u8))
                {
                    this.Feed(System.Text.Encoding.ASCII.GetBytes(this.FirmwareResponse));
                    return ValueTask.CompletedTask;
                }

                if (bytes.SequenceEqual("AT+DEVTYPE=?"u8))
                {
                    this.Feed(System.Text.Encoding.ASCII.GetBytes(this.ModelResponse));
                    return ValueTask.CompletedTask;
                }

                var address = bytes[1];
                var count = bytes[2];
                if (bytes[0] == 0xC2 && !this.IgnoreTemporaryWrites)
                {
                    bytes[3..].CopyTo(this.registers.AsSpan(address));
                }

                this.Feed([0xC1, address, count, .. this.registers.AsSpan(address, count)]);
            }

            return ValueTask.CompletedTask;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (this.Position == this.Length)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            return await base.ReadAsync(buffer, cancellationToken);
        }
    }
}

