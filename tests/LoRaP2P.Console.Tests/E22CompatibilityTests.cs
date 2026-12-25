using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;
using LoRaP2P.Radio.Waveshare;

namespace LoRaP2P.Console.Tests;

[TestFixture]
internal sealed class E22CompatibilityTests
{
    private static readonly E22CompatibilityConfiguration DefaultConfiguration = new();

    private static RadioConfiguration ValidInteropProfile => new()
    {
        FrequencyHertz = 868_125_000,
        SpreadingFactor = SpreadingFactor.Sf11,
        Bandwidth = SignalBandwidth.Khz500,
        CodingRate = CodingRate.FourOfFive,
        PreambleSymbols = 16,
        SyncWord = 0x54,
        PayloadCrcEnabled = true,
        ImplicitHeader = false,
        InvertIq = false,
        LowDataRateOptimize = true
    };

    [Test]
    public void InteropProfileAcceptsVerifiedMixedBoardSettings()
    {
        Assert.DoesNotThrow(() => E22InteropProfile.Validate(ValidInteropProfile));
    }

    [Test]
    public void InteropProfileRejectsGenericRfm95SyncWord()
    {
        var configuration = ValidInteropProfile with { SyncWord = 0x34 };

        var exception = Assert.Throws<ArgumentException>(() => E22InteropProfile.Validate(configuration));

        Assert.That(exception!.Message, Does.Contain("SyncWord 84 (0x54)"));
    }

    [TestCase(900_000_000, SpreadingFactor.Sf11, SignalBandwidth.Khz500, CodingRate.FourOfFive, 16, true, 0x54)]
    [TestCase(868_125_000, SpreadingFactor.Sf7, SignalBandwidth.Khz500, CodingRate.FourOfFive, 16, true, 0x54)]
    [TestCase(868_125_000, SpreadingFactor.Sf11, SignalBandwidth.Khz125, CodingRate.FourOfFive, 16, true, 0x54)]
    [TestCase(868_125_000, SpreadingFactor.Sf11, SignalBandwidth.Khz500, CodingRate.FourOfSix, 16, true, 0x54)]
    [TestCase(868_125_000, SpreadingFactor.Sf11, SignalBandwidth.Khz500, CodingRate.FourOfFive, 8, true, 0x54)]
    [TestCase(868_125_000, SpreadingFactor.Sf11, SignalBandwidth.Khz500, CodingRate.FourOfFive, 16, false, 0x54)]
    public void InteropProfileRejectsMismatchedRadioSettings(
        double frequency,
        SpreadingFactor spreadingFactor,
        SignalBandwidth bandwidth,
        CodingRate codingRate,
        int preambleSymbols,
        bool lowDataRateOptimize,
        int syncWord)
    {
        var configuration = ValidInteropProfile with
        {
            FrequencyHertz = frequency,
            SpreadingFactor = spreadingFactor,
            Bandwidth = bandwidth,
            CodingRate = codingRate,
            PreambleSymbols = (ushort)preambleSymbols,
            LowDataRateOptimize = lowDataRateOptimize,
            SyncWord = (byte)syncWord
        };

        Assert.Throws<ArgumentException>(() => E22InteropProfile.Validate(configuration));
    }

    [Test]
    public void EncodeMatchesHardwareCaptureWithoutKey()
    {
        var payload = new byte[] { 1, 2, 3, 4, 5 };

        var frame = E22WireFormat.Encode(payload, DefaultConfiguration);

        Assert.That(frame, Is.EqualTo(new byte[]
        {
            0x2C, 0x12, 0xA1, 0x00, 0x00, 0x00, 0x00, 0x05,
            0x13, 0x10, 0x11, 0x16, 0x17
        }));
    }

    [Test]
    public void EncodesKeyNetworkAndAddress()
    {
        var configuration = new E22CompatibilityConfiguration
        {
            NetworkId = 0x5A,
            Address = 0x1234,
            EncryptionKey = 0xABCD
        };
        var payload = new byte[] { 0, 0, 0, 0 };

        var frame = E22WireFormat.Encode(payload, configuration);

        // key=ABCD -> mask 0x74, checksum 0x00, b2=A0^CD=6D, b3=01^AB=AA.
        Assert.That(frame, Is.EqualTo(new byte[]
        {
            0x2C, 0x12, 0x6D, 0xAA, 0x5A, 0x12, 0x34, 0x04,
            0x74, 0x74, 0x74, 0x74
        }));
    }

    [Test]
    public void EncodeMatchesHardwareCaptureOfCobsFrame()
    {
        var uartFrame = WaveshareFraming.Encode("ping"u8);

        Assert.That(uartFrame, Is.EqualTo(new byte[] { 0, 6, 4, 0x70, 0x69, 0x6E, 0x67, 0 }));
        Assert.That(E22WireFormat.Encode(uartFrame, DefaultConfiguration), Is.EqualTo(new byte[]
        {
            0x2C, 0x12, 0xB2, 0x13, 0x00, 0x00, 0x00, 0x08,
            0x12, 0x14, 0x16, 0x62, 0x7B, 0x7C, 0x75, 0x12
        }));
    }

    [TestCase(0x0000)]
    [TestCase(0x0001)]
    [TestCase(0x0100)]
    [TestCase(0x1234)]
    [TestCase(0xABCD)]
    [TestCase(0xFFFF)]
    public void RoundTripsAllKeyValues(int key)
    {
        var configuration = new E22CompatibilityConfiguration
        {
            NetworkId = 0xA5,
            Address = 0xBEEF,
            EncryptionKey = (ushort)key
        };
        var payload = new byte[] { 0x00, 0x01, 0x7F, 0x80, 0xFF, 0x42 };

        var frame = E22WireFormat.Encode(payload, configuration);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(E22WireFormat.TryDecode(frame, configuration, out var decoded), Is.True);
            Assert.That(decoded, Is.EqualTo(payload));
        }
    }

    [Test]
    public void RejectsInvalidHeaderChecksumLengthNetworkAndAddress()
    {
        var configuration = new E22CompatibilityConfiguration
        {
            NetworkId = 0x55,
            Address = 0x1234,
            EncryptionKey = 0x1234
        };
        var valid = E22WireFormat.Encode(new byte[] { 1, 2, 3 }, configuration);

        var cases = new List<byte[]>();
        var wrongMagic = (byte[])valid.Clone();
        wrongMagic[0]++;
        cases.Add(wrongMagic);
        var wrongChecksum = (byte[])valid.Clone();
        wrongChecksum[2]++;
        cases.Add(wrongChecksum);
        var wrongLength = (byte[])valid.Clone();
        wrongLength[7]++;
        cases.Add(wrongLength);
        var wrongNetwork = (byte[])valid.Clone();
        wrongNetwork[4]++;
        cases.Add(wrongNetwork);
        var wrongAddress = (byte[])valid.Clone();
        wrongAddress[6]++;
        cases.Add(wrongAddress);
        cases.Add(valid[..8]);
        cases.Add(valid[..^1]);

        foreach (var frame in cases)
        {
            Assert.That(E22WireFormat.TryDecode(frame, configuration, out _), Is.False);
        }
    }

    [Test]
    public async Task CompatibilityRadioTransmitsCobsWrappedE22Frame()
    {
        var inner = new FakeLoraRadio();
        await using var radio = new E22CompatibilityRadio(inner, DefaultConfiguration);

        await radio.TransmitAsync("ping"u8.ToArray());

        Assert.That(inner.TransmittedPayload, Is.EqualTo(new byte[]
        {
            0x2C, 0x12, 0xB2, 0x13, 0x00, 0x00, 0x00, 0x08,
            0x12, 0x14, 0x16, 0x62, 0x7B, 0x7C, 0x75, 0x12
        }));
    }

    [Test]
    public async Task CompatibilityRadioDecodesCobsAndE22FrameAndPreservesReceptionValues()
    {
        var inner = new FakeLoraRadio();
        inner.QueueReceivedPacket(new ReceivedPacket(
            new byte[]
            {
                0x2C, 0x12, 0xB2, 0x13, 0x00, 0x00, 0x00, 0x08,
                0x12, 0x14, 0x16, 0x62, 0x7B, 0x7C, 0x75, 0x12
            },
            true,
            -39,
            9.25));
        await using var radio = new E22CompatibilityRadio(inner, DefaultConfiguration);

        var packet = await radio.ReceiveSingleAsync(TimeSpan.FromSeconds(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(packet, Is.Not.Null);
            Assert.That(packet!.Payload, Is.EqualTo("ping"u8.ToArray()));
            Assert.That(packet.IsCrcValid, Is.True);
            Assert.That(packet.PacketRssiDbm, Is.EqualTo(-39));
            Assert.That(packet.PacketSnrDb, Is.EqualTo(9.25));
        }
    }

    [Test]
    public async Task CompatibilityRadioSkipsInvalidFramesUntilValidFrameArrives()
    {
        var inner = new FakeLoraRadio();
        var valid = E22WireFormat.Encode(WaveshareFraming.Encode(new byte[] { 9, 8, 7 }), DefaultConfiguration);
        var invalidChecksum = (byte[])valid.Clone();
        invalidChecksum[2] ^= 0xFF;
        inner.QueueReceivedPacket(new ReceivedPacket(invalidChecksum, true, -80, 1));
        inner.QueueReceivedPacket(new ReceivedPacket(valid, true, -50, 6));
        await using var radio = new E22CompatibilityRadio(inner, DefaultConfiguration);

        var packet = await radio.ReceiveSingleAsync(TimeSpan.FromSeconds(1));

        Assert.That(packet?.Payload, Is.EqualTo(new byte[] { 9, 8, 7 }));
    }

    [Test]
    public async Task CompatibilityRadioSkipsInvalidCobsPayloadInsideValidE22Frame()
    {
        var inner = new FakeLoraRadio();
        var invalidUartFrame = new byte[] { 0, 3, 5, 1, 2, 3, 0 };
        inner.QueueReceivedPacket(new ReceivedPacket(
            E22WireFormat.Encode(invalidUartFrame, DefaultConfiguration), true, -60, 4));
        await using var radio = new E22CompatibilityRadio(inner, DefaultConfiguration);

        var packet = await radio.ReceiveSingleAsync(TimeSpan.FromSeconds(1));

        Assert.That(packet, Is.Null);
    }

    [Test]
    public void CompatibilityRadioRejectsPayloadTooLargeForWaveshareFraming()
    {
        var inner = new FakeLoraRadio();
        var radio = new E22CompatibilityRadio(inner, DefaultConfiguration);

        Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => radio.TransmitAsync(new byte[WaveshareFraming.MaximumPayloadLength + 1]));
    }
}
