using System.Text.Json;
using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;
using LoRaP2P.TestSupport;
using NUnit.Framework;

namespace LoRaP2P.Monitor.Tests;

[TestFixture]
internal sealed class CaptureTests
{
    private static readonly DateTimeOffset ReceivedAt = new(2026, 12, 26, 13, 30, 0, TimeSpan.Zero);
    private static readonly double[] SinglePassFrequencies = [868_125_000, 869_125_000];
    private DirectoryInfo directory = null!;

    [SetUp]
    public void SetUp() => this.directory = Directory.CreateTempSubdirectory("lorap2p-monitor-tests-");

    [TearDown]
    public void TearDown() => this.directory.Delete(recursive: true);

    [Test]
    public async Task ScanCyclesProfilesAndRecordsTheirPacketsWithoutTransmitting()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var path = Path.Combine(this.directory.FullName, "capture.json");
        await using var capture = await CaptureFile.OpenAsync(path, stop.Token);
        await using var radio = new FakeRadio();
        var scanner = new RadioScanner(capture, TimeSpan.FromSeconds(2), new FixedTimeProvider());
        var tunes = new List<double>();
        
        var first = Rfm9xCaptureProfile.FromConfiguration(new RadioConfiguration());
        var second = Rfm9xCaptureProfile.FromConfiguration(new RadioConfiguration
        {
            FrequencyHertz = 868_500_000,
            SpreadingFactor = SpreadingFactor.Sf12,
            SyncWord = 18,
            InvertIq = true
        });
        
        ScanStep[] steps =
        [
            new(first, _ =>
            {
                tunes.Add(first.FrequencyHertz);
                if (tunes.Count == 1)
                {
                    radio.QueueReceivedPacket(new ReceivedPacket([.. "test"u8], true, -74, 3.5));
                    radio.QueueReceivedPacket(new ReceivedPacket([0xFF], true, -75, 4));
                }
                else
                {
                    radio.QueueReceivedPacket(new ReceivedPacket([0x01], false, -65, 2), stop.Cancel);
                }

                return Task.CompletedTask;
            }),
            new(second, _ =>
            {
                tunes.Add(second.FrequencyHertz);
                radio.QueueReceivedPacket(new ReceivedPacket([.. "second"u8], true, -81, -2));
                return Task.CompletedTask;
            })
        ];

        await scanner.RunAsync(radio, steps, stop.Token);

        using var archive = JsonDocument.Parse(await File.ReadAllTextAsync(path, CancellationToken.None));
        var entries = archive.RootElement;
        Assert.That(entries.GetArrayLength(), Is.EqualTo(4));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(tunes, Is.EqualTo([first.FrequencyHertz, second.FrequencyHertz, first.FrequencyHertz]));
            Assert.That(radio.TransmittedPayloads, Is.Empty);
            Assert.That(entries[0].GetProperty("timestamp").GetString(), Is.EqualTo("2026-12-26T13:30:00Z"));
            Assert.That(entries[0].GetProperty("payloadHex").GetString(), Is.EqualTo("74657374"));
            Assert.That(entries[0].GetProperty("text").GetString(), Is.EqualTo("test"));
            Assert.That(entries[0].GetProperty("rssiDbm").GetInt32(), Is.EqualTo(-74));
            Assert.That(entries[0].GetProperty("snrDb").GetDouble(), Is.EqualTo(3.5));
            Assert.That(entries[1].GetProperty("text").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(entries[2].GetProperty("profile").GetProperty("frequencyHertz").GetDouble(), Is.EqualTo(second.FrequencyHertz));
            Assert.That(entries[2].GetProperty("profile").GetProperty("spreadingFactor").GetInt32(), Is.EqualTo(12));
            Assert.That(entries[2].GetProperty("profile").GetProperty("syncWord").GetInt32(), Is.EqualTo(18));
            Assert.That(entries[2].GetProperty("profile").GetProperty("invertIq").GetBoolean(), Is.True);
            Assert.That(entries[2].GetProperty("profile").GetProperty("lowDataRateOptimize").GetBoolean(), Is.True);
            Assert.That(entries[3].GetProperty("profile").GetProperty("frequencyHertz").GetDouble(), Is.EqualTo(first.FrequencyHertz));
            Assert.That(entries[3].GetProperty("crcValid").GetBoolean(), Is.False);
        }
    }

    [Test]
    public async Task SinglePassStopsAfterVisitingEveryProfileOnce()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var path = Path.Combine(this.directory.FullName, "capture.json");
        await using var capture = await CaptureFile.OpenAsync(path, stop.Token);
        await using var radio = new FakeRadio();
        var scanner = new RadioScanner(capture, TimeSpan.FromSeconds(2), new FixedTimeProvider(), singlePass: true);
        var tuned = new List<double>();
        var steps = SinglePassFrequencies.Select(frequency => new ScanStep(
            Rfm9xCaptureProfile.FromConfiguration(new RadioConfiguration { FrequencyHertz = frequency }),
            _ =>
            {
                tuned.Add(frequency);
                if (tuned.Count > SinglePassFrequencies.Length)
                {
                    stop.Cancel();
                }

                return Task.CompletedTask;
            }));

        var completed = await scanner.RunAsync(radio, steps, stop.Token);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(completed, Is.EqualTo(2));
            Assert.That(tuned, Is.EqualTo(SinglePassFrequencies));
        }
    }

    [Test]
    public async Task ScanUpdatesThreeDisplayLinesWhenFrequencyOrPacketCountsChange()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var path = Path.Combine(this.directory.FullName, "capture.json");
        await using var capture = await CaptureFile.OpenAsync(path, stop.Token);
        await using var radio = new FakeRadio();
        var displayFrames = new List<IReadOnlyList<string>>();
        var scanner = new RadioScanner(
            capture,
            TimeSpan.FromSeconds(2),
            new FixedTimeProvider(),
            singlePass: true,
            reportStatus: status => displayFrames.Add(status.ToDisplayLines()));
        var first = Rfm9xCaptureProfile.FromConfiguration(new RadioConfiguration());
        var second = first with { FrequencyHertz = 868_625_000 };
        ScanStep[] steps =
        [
            new(first, _ =>
            {
                radio.QueueReceivedPacket(new ReceivedPacket([0xFF], false, -123, -12.25));
                radio.QueueReceivedPacket(new ReceivedPacket([.. "test"u8], true, -74, 3.5));
                return Task.CompletedTask;
            }),
            new(first with { SyncWord = 18 }, _ => Task.CompletedTask),
            new(second, _ =>
            {
                radio.QueueReceivedPacket(new ReceivedPacket([.. "test"u8], null, null, null));
                return Task.CompletedTask;
            })
        ];

        await scanner.RunAsync(radio, steps, stop.Token);

        string[][] expectedFrames =
        [
            ["Freq 868.125 MHz", "SNR --", "Pkts 0/0"],
            ["Freq 868.125 MHz", "SNR -12.25 dB", "Pkts 1/0"],
            ["Freq 868.125 MHz", "SNR 3.5 dB", "Pkts 2/1"],
            ["Freq 868.625 MHz", "SNR 3.5 dB", "Pkts 2/1"],
            ["Freq 868.625 MHz", "SNR 3.5 dB", "Pkts 3/1"]
        ];
        Assert.That(displayFrames, Is.EqualTo(expectedFrames));
    }

    [Test]
    public async Task AppendPreservesEarlierCapturesAcrossRestarts()
    {
        var path = Path.Combine(this.directory.FullName, "capture.json");
        var profile = new WaveshareCaptureProfile(19, 9_600, 4, 5, true);
        var received = new ReceivedPacket([.. "message"u8], null, -92, null);
        await using (var capture = await CaptureFile.OpenAsync(path, CancellationToken.None))
        {
            Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo("[]"));
            await capture.AppendAsync([CaptureEntry.FromPacket(ReceivedAt, profile, received)], CancellationToken.None);
        }

        await using (var capture = await CaptureFile.OpenAsync(path, CancellationToken.None))
        {
            await capture.AppendAsync([CaptureEntry.FromPacket(ReceivedAt.AddSeconds(1), profile, received)], CancellationToken.None);
        }

        using var archive = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        var entries = archive.RootElement;
        Assert.That(entries.GetArrayLength(), Is.EqualTo(2));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(entries[0].GetProperty("timestamp").GetDateTimeOffset(), Is.EqualTo(ReceivedAt));
            Assert.That(entries[1].GetProperty("timestamp").GetDateTimeOffset(), Is.EqualTo(ReceivedAt.AddSeconds(1)));
            Assert.That(entries[1].GetProperty("profile").GetProperty("channel").GetByte(), Is.EqualTo(19));
            Assert.That(entries[1].GetProperty("profile").GetProperty("airRateBitsPerSecond").GetInt32(), Is.EqualTo(9_600));
            Assert.That(entries[1].GetProperty("profile").GetProperty("frequencyHertz").GetDouble(), Is.EqualTo(869_125_000));
            Assert.That(entries[1].GetProperty("crcValid").ValueKind, Is.EqualTo(JsonValueKind.Null));
        }
    }

    [TestCase("{")]
    [TestCase("{\"existing\":true}")]
    [TestCase("[1]")]
    [TestCase("null")]
    public async Task InvalidCaptureFileIsPreserved(string contents)
    {
        var path = Path.Combine(this.directory.FullName, "capture.json");
        await File.WriteAllTextAsync(path, contents);

        await Assert.ThatAsync(async () =>
        {
            await using var capture = await CaptureFile.OpenAsync(path, CancellationToken.None);
        }, Throws.TypeOf<JsonException>());
        Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo(contents));
    }

    [Test]
    public async Task OnlyOneMonitorCanWriteToAnArchive()
    {
        var path = Path.Combine(this.directory.FullName, "capture.json");
        await using var capture = await CaptureFile.OpenAsync(path, CancellationToken.None);

        await Assert.ThatAsync(() => CaptureFile.OpenAsync(path, CancellationToken.None), Throws.TypeOf<IOException>());
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ReceivedAt;
    }
}
