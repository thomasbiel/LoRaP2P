using LoRaP2P.Radio;
using NUnit.Framework;

namespace LoRaP2P.Monitor.Tests;

[TestFixture]
internal sealed class ScanSettingsTests
{
    [Test]
    public async Task BundledPlanCoversAllSupportedSpreadingFactorsAndBandwidthsAcrossEu868()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var settings = await MonitorSettings.LoadAsync(path, CancellationToken.None);
        var plan = settings.Adafruit.GetConfigurations().ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(settings.Hat, Is.EqualTo(MonitorHat.AdafruitRadioBonnet));
            Assert.That(settings.DwellMilliseconds, Is.EqualTo(2_000));
            Assert.That(plan, Has.Length.EqualTo(4_104));
            Assert.That(plan[0].FrequencyHertz, Is.EqualTo(868_125_000));
            Assert.That(plan.Min(profile => profile.FrequencyHertz), Is.EqualTo(863_000_000));
            Assert.That(plan.Max(profile => profile.FrequencyHertz), Is.EqualTo(870_000_000));
            Assert.That(plan.Select(profile => profile.SpreadingFactor).Distinct(), Is.EquivalentTo(Enum.GetValues<SpreadingFactor>()));
            Assert.That(plan.Select(profile => profile.Bandwidth).Distinct(), Is.EquivalentTo(Enum.GetValues<SignalBandwidth>()));
        }
    }

    [Test]
    public void CustomPlanCanSweepEverySyncWordOnOneFrequency()
    {
        var settings = new Rfm9xScanSettings
        {
            FrequenciesHertz = [868_300_000, 868_300_000],
            SpreadingFactors = [SpreadingFactor.Sf9],
            Bandwidths = [SignalBandwidth.Khz125],
            IqInversions = [false],
            ScanAllSyncWords = true
        };

        var plan = settings.GetConfigurations().ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(plan, Has.Length.EqualTo(256));
            Assert.That(plan.Select(profile => profile.FrequencyHertz).Distinct().Single(), Is.EqualTo(868_300_000));
            Assert.That(plan.Select(profile => (int)profile.SyncWord), Is.EquivalentTo(Enumerable.Range(0, 256)));
        }
    }

    [Test]
    public void DefaultWavesharePlanStartsAtTheConsoleProfileAndScansTheEu868Channels()
    {
        var plan = new WaveshareScanSettings().GetProfiles().ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(plan, Has.Length.EqualTo(56));
            Assert.That(plan[0], Is.EqualTo(((byte)18, 2_400)));
            Assert.That(plan.Select(profile => (int)profile.Channel).Distinct(), Is.EquivalentTo(Enumerable.Range(13, 7)));
        }
    }
}
