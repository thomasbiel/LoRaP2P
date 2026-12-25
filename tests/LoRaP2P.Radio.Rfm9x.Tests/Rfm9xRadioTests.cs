namespace LoRaP2P.Radio.Rfm9x.Tests;

public sealed class Rfm9xRadioTests : IAsyncDisposable
{
    private static readonly bool[] ExpectedResetStates = [true, false];
    private FakeRfm9xRegisterTransport transport = null!;
    private Rfm9xRadio radio = null!;
    private RadioConfiguration configuration = null!;

    [SetUp]
    public void SetUp()
    {
        this.transport = new FakeRfm9xRegisterTransport();
        this.radio = new Rfm9xRadio(this.transport);
        this.configuration = new RadioConfiguration();
    }

    [TearDown]
    public async Task TearDown()
    {
        await this.DisposeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await this.radio.DisposeAsync();
    }

    [Test]
    public async Task ConfigureWritesEu868ModemProfile()
    {
        await this.radio.ConfigureAsync(this.configuration);

        var frequencyValue = Rfm9xFrequency.ToRegisterValue(868_125_000);
        Assert.Multiple(() =>
        {
            Assert.That(this.transport.ReadByte(0x06), Is.EqualTo((byte)(frequencyValue >> 16)));
            Assert.That(this.transport.ReadByte(0x07), Is.EqualTo((byte)(frequencyValue >> 8)));
            Assert.That(this.transport.ReadByte(0x08), Is.EqualTo((byte)frequencyValue));
            Assert.That(this.transport.ReadByte(0x09), Is.EqualTo(0x8C));
            Assert.That(this.transport.ReadByte(0x1D), Is.EqualTo(0x72));
            Assert.That(this.transport.ReadByte(0x1E), Is.EqualTo(0x74));
            Assert.That(this.transport.ReadByte(0x26), Is.EqualTo(0x04));
            Assert.That(this.transport.ReadByte(0x39), Is.EqualTo(0x34));
            Assert.That(this.transport.ReadByte(0x01), Is.EqualTo(0x81));
        });
    }

    [Test]
    public async Task ConfigureWritesMaximumOutputPower()
    {
        await this.radio.ConfigureAsync(this.configuration with { OutputPowerDbm = 17 });

        Assert.That(this.transport.ReadByte(0x09), Is.EqualTo(0x8F));
    }

    [TestCase(SignalBandwidth.Khz125, false, 0x0C)]
    [TestCase(SignalBandwidth.Khz500, false, 0x04)]
    [TestCase(SignalBandwidth.Khz500, true, 0x0C)]
    public async Task ConfigureWritesLowDataRateOptimization(SignalBandwidth bandwidth, bool enable, int expectedRegister)
    {
        await this.radio.ConfigureAsync(this.configuration with
        {
            SpreadingFactor = SpreadingFactor.Sf11,
            Bandwidth = bandwidth,
            LowDataRateOptimize = enable
        });

        Assert.That(this.transport.ReadByte(0x26), Is.EqualTo(expectedRegister));
    }

    [TestCase(0)]
    [TestCase(2)]
    public async Task TransmitWaitsForClearCadAndCompletesOnTxDone(int busyScans)
    {
        await this.radio.ConfigureAsync(this.configuration);

        List<byte> dioMappings = [];
        var scans = 0;
        this.transport.OpModeWritten = mode =>
        {
            if (mode == 0x87)
            {
                dioMappings.Add(this.transport.ReadByte(0x40));
                this.SignalIrq(scans++ < busyScans ? (byte)0x05 : (byte)0x04);
            }
            else if (mode == 0x83)
            {
                dioMappings.Add(this.transport.ReadByte(0x40));
                this.SignalIrq(0x08);
            }
        };

        var result = await this.radio.TransmitAsync(new byte[] { 0x10, 0x20, 0x30 });

        Assert.Multiple(() =>
        {
            Assert.That(dioMappings, Is.EqualTo(Enumerable.Repeat((byte)0x80, busyScans + 1).Append((byte)0x40)));
            Assert.That(this.transport.LastFifoWrite, Is.EqualTo(new byte[] { 0x10, 0x20, 0x30 }));
            Assert.That(this.transport.ReadByte(0x22), Is.EqualTo(3));
            Assert.That(this.transport.ReadByte(0x01), Is.EqualTo(0x81));
            Assert.That(result.TimeOnAir, Is.GreaterThan(TimeSpan.Zero));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task TransmitTimesOutWithoutClearCadAndReturnsToStandby(bool signalBusyChannel)
    {
        await this.radio.ConfigureAsync(this.configuration with { OperationTimeout = TimeSpan.FromMilliseconds(150) });
        this.transport.OpModeWritten = mode =>
        {
            if (mode == 0x87 && signalBusyChannel)
            {
                this.SignalIrq(0x05);
            }
        };

        var error = await Assert.ThrowsAsync<TimeoutException>(() => this.radio.TransmitAsync(new byte[] { 1 }));
        Assert.That(error?.Message, Does.Contain("CAD"));
        this.AssertStandbyWithoutTransmission();
    }

    [Test]
    public async Task CancelDuringCadReturnsToStandbyWithoutTransmitting()
    {
        await this.radio.ConfigureAsync(this.configuration);
        using var cancellation = new CancellationTokenSource();
        var transmission = this.radio.TransmitAsync(new byte[] { 1 }, cancellation.Token);
        Assert.That(this.transport.ReadByte(0x01), Is.EqualTo(0x87));
        cancellation.Cancel();

        await Assert.ThatAsync(() => transmission, Throws.InstanceOf<OperationCanceledException>());
        this.AssertStandbyWithoutTransmission();
    }

    [Test]
    public async Task ReceiveReturnsPayloadAndSignalMetrics()
    {
        await this.radio.ConfigureAsync(this.configuration);

        var reception = this.radio.ReceiveSingleAsync(TimeSpan.FromSeconds(1));
        Assert.That(this.transport.ReadByte(0x01), Is.EqualTo(0x85));
        this.transport.SetRegister(0x10, 0x00);
        this.transport.SetRegister(0x13, 0x03);
        this.transport.SetFifoReadData([0xAA, 0xBB, 0xCC]);
        this.transport.SetRegister(0x19, unchecked((byte)-8));
        this.transport.SetRegister(0x1A, 100);
        this.transport.SetRegister(0x1C, 0x40);
        this.transport.SetRegister(0x12, 0x40);
        this.transport.SignalDio0();

        var packet = await reception;

        Assert.That(packet, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(packet!.Payload, Is.EqualTo(new byte[] { 0xAA, 0xBB, 0xCC }));
            Assert.That(packet.IsCrcValid, Is.True);
            Assert.That(packet.PacketSnrDb, Is.EqualTo(-2));
            Assert.That(packet.PacketRssiDbm, Is.EqualTo(-59));
            Assert.That(this.transport.ReadByte(0x01), Is.EqualTo(0x81));
        });
    }

    [Test]
    public async Task ReceiveTimeoutReturnsRadioFromContinuousReceptionToStandby()
    {
        await this.radio.ConfigureAsync(this.configuration);

        var reception = this.radio.ReceiveSingleAsync(TimeSpan.FromMilliseconds(200));
        Assert.That(this.transport.ReadByte(0x01), Is.EqualTo(0x85));
        var packet = await reception;

        Assert.Multiple(() =>
        {
            Assert.That(packet, Is.Null);
            Assert.That(this.transport.ReadByte(0x01), Is.EqualTo(0x81));
            Assert.That(this.transport.ReadByte(0x12), Is.Zero);
        });
    }

    [Test]
    public async Task ObserveChannelActivityCountsPreamblesWithoutTransmitting()
    {
        await this.radio.ConfigureAsync(this.configuration);
        Queue<byte> responses = new([0x05, 0x04]);
        this.transport.OpModeWritten = mode =>
        {
            if (mode == 0x87 && responses.TryDequeue(out var flags))
            {
                this.SignalIrq(flags);
            }
        };

        var result = await this.radio.ObserveChannelActivityAsync(TimeSpan.FromMilliseconds(150));

        Assert.Multiple(() =>
        {
            Assert.That(result.Scans, Is.EqualTo(2));
            Assert.That(result.Detections, Is.EqualTo(1));
        });
        this.AssertStandbyWithoutTransmission();
    }

    private void SignalIrq(byte flags)
    {
        this.transport.SetRegister(0x12, flags);
        this.transport.SignalDio0();
    }

    private void AssertStandbyWithoutTransmission()
    {
        Assert.Multiple(() =>
        {
            Assert.That(this.transport.ReadByte(0x01), Is.EqualTo(0x81));
            Assert.That(this.transport.ReadByte(0x12), Is.Zero);
            Assert.That(this.transport.LastFifoWrite, Is.Empty);
        });
    }

    [Test]
    public async Task ResetAndProbeUseExpectedHardwareSequence()
    {
        await this.radio.ResetAsync();
        var version = await this.radio.ProbeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(this.transport.ResetStates, Is.EqualTo(ExpectedResetStates));
            Assert.That(version, Is.EqualTo(0x12));
        });
    }
}
