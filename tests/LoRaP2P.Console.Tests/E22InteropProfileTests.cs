using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;

namespace LoRaP2P.Console.Tests;

[TestFixture]
internal sealed class E22InteropProfileTests
{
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
}
