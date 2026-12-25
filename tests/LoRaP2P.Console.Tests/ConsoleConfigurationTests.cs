namespace LoRaP2P.Console.Tests;

[TestFixture]
internal sealed class ConsoleConfigurationTests
{
    [TestCase("""{ "FrequencyHertz": 868125000 }""", false)]
    [TestCase("""{ "Hat": "AdafruitRadioBonnet", "Waveshare": "unused" }""", false)]
    [TestCase("""{ "Hat": "wavesharesx1262", "Waveshare": { "PortName": "/dev/ttyS0", "PacketRssiEnabled": false }, "Bandwidth": "unused" }""", true)]
    public async Task LoadsOnlySelectedHardwareSettings(string json, bool waveshare)
    {
        var path = await WriteConfigurationAsync(json);
        try
        {
            var configuration = await ConsoleConfiguration.LoadAsync(path, CancellationToken.None);
            if (waveshare)
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(configuration.RadioBonnet, Is.Null);
                    Assert.That(configuration.Waveshare?.PortName, Is.EqualTo("/dev/ttyS0"));
                    Assert.That(configuration.Waveshare?.OutputPowerDbm, Is.EqualTo(10));
                    Assert.That(configuration.Waveshare?.PacketRssiEnabled, Is.False);
                }
            }
            else
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(configuration.RadioBonnet, Is.Not.Null);
                    Assert.That(configuration.Waveshare, Is.Null);
                }
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestCase("AdafruitRadioBonnet")]
    [TestCase("WaveshareSx1262")]
    public async Task LoadsSharedE22CompatibilitySettings(string hat)
    {
        var path = await WriteConfigurationAsync("""
            {
              "Hat": "<HAT>",
              "E22Compatibility": { "NetworkId": 90, "Address": 4660, "EncryptionKey": 43981 }
            }
            """.Replace("<HAT>", hat));
        try
        {
            var configuration = await ConsoleConfiguration.LoadAsync(path, CancellationToken.None);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(configuration.E22Compatibility?.NetworkId, Is.EqualTo(0x5A));
                Assert.That(configuration.E22Compatibility?.Address, Is.EqualTo(0x1234));
                Assert.That(configuration.E22Compatibility?.EncryptionKey, Is.EqualTo(0xABCD));
                if (hat == "WaveshareSx1262")
                {
                    Assert.That(configuration.Waveshare?.NetworkId, Is.EqualTo(0x5A));
                    Assert.That(configuration.Waveshare?.Address, Is.EqualTo(0x1234));
                    Assert.That(configuration.Waveshare?.EncryptionKey, Is.EqualTo(0xABCD));
                }
                else
                {
                    Assert.That(configuration.RadioBonnet, Is.Not.Null);
                }
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task RejectsUnknownHat()
    {
        var path = await WriteConfigurationAsync("""{ "Hat": "other" }""");
        try
        {
            await Assert.ThrowsAsync<System.Text.Json.JsonException>(
                () => ConsoleConfiguration.LoadAsync(path, CancellationToken.None));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static async Task<string> WriteConfigurationAsync(string json)
    {
        var path = Path.GetTempFileName();
        await File.WriteAllTextAsync(path, json);
        return path;
    }
}
