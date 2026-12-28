using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;

namespace LoRaP2P.Monitor;

internal sealed class Rfm9xScanSettings
{
    public RadioConfiguration Radio { get; init; } = new();
    public int StartFrequencyHertz { get; init; } = 863_000_000;
    public int EndFrequencyHertz { get; init; } = 870_000_000;
    public int FrequencyStepHertz { get; init; } = 125_000;
    public int[]? FrequenciesHertz { get; init; }
    public SpreadingFactor[] SpreadingFactors { get; init; } = Enum.GetValues<SpreadingFactor>();
    public SignalBandwidth[] Bandwidths { get; init; } = Enum.GetValues<SignalBandwidth>();
    public int[] SyncWords { get; init; } = [0x34, 0x12];
    public bool ScanAllSyncWords { get; init; }
    public bool[] IqInversions { get; init; } = [false, true];

    public IEnumerable<RadioConfiguration> GetConfigurations()
    {
        this.Radio.Validate();
        if (this.Radio.ImplicitHeader)
        {
            throw new ArgumentException("The monitor requires explicit LoRa headers.");
        }

        var frequencies = this.GetFrequencies();
        var syncWords = this.ScanAllSyncWords
            ? [.. this.SyncWords.Concat(Enumerable.Range(0, 256)).Distinct()]
            : DistinctValues(this.SyncWords, nameof(this.SyncWords));
        
        if (syncWords.Any(word => word is < byte.MinValue or > byte.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(this.SyncWords), "Sync words must be between 0 and 255.");
        }

        var spreadingFactors = DistinctValues(this.SpreadingFactors, nameof(this.SpreadingFactors));
        var bandwidths = DistinctValues(this.Bandwidths, nameof(this.Bandwidths));
        var iqInversions = DistinctValues(this.IqInversions, nameof(this.IqInversions));

        return from frequency in frequencies
            from bandwidth in bandwidths
            from spreadingFactor in spreadingFactors
            from invertIq in iqInversions
            from syncWord in syncWords
            select this.Radio with
            {
                FrequencyHertz = frequency,
                Bandwidth = bandwidth,
                SpreadingFactor = spreadingFactor,
                InvertIq = invertIq,
                SyncWord = (byte)syncWord
            };
    }

    private IEnumerable<double> GetFrequencies()
    {
        if (this.FrequenciesHertz is { } explicitFrequencies)
        {
            var frequencies = DistinctValues(explicitFrequencies, nameof(this.FrequenciesHertz));
            foreach (var frequency in frequencies)
            {
                ValidateFrequency(frequency, nameof(this.FrequenciesHertz));
            }

            return frequencies.Select(frequency => (double)frequency);
        }

        ValidateFrequency(this.StartFrequencyHertz, nameof(this.StartFrequencyHertz));
        ValidateFrequency(this.EndFrequencyHertz, nameof(this.EndFrequencyHertz));
        ArgumentOutOfRangeException.ThrowIfLessThan(this.EndFrequencyHertz, this.StartFrequencyHertz, nameof(this.EndFrequencyHertz));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(this.FrequencyStepHertz, nameof(this.FrequencyStepHertz));

        var count = (this.EndFrequencyHertz - this.StartFrequencyHertz) / this.FrequencyStepHertz + 1;
        var range = Enumerable.Range(0, count).Select(index => (double)(this.StartFrequencyHertz + index * this.FrequencyStepHertz));
        var preferred = this.Radio.FrequencyHertz;
        if (preferred >= this.StartFrequencyHertz && preferred <= this.EndFrequencyHertz)
        {
            range = range.Where(frequency => frequency != preferred).Prepend(preferred);
        }

        var end = this.EndFrequencyHertz;
        return preferred == end || (end - this.StartFrequencyHertz) % this.FrequencyStepHertz == 0 ? range : range.Append(end);
    }

    private static T[] DistinctValues<T>(T[] values, string name)
    {
        ArgumentOutOfRangeException.ThrowIfZero(values.Length, name);
        return [.. values.Distinct()];
    }

    private static void ValidateFrequency(int frequency, string name)
    {
        if (frequency is < 863_000_000 or > 870_000_000)
        {
            throw new ArgumentOutOfRangeException(name, "EU868 frequencies must be between 863 and 870 MHz.");
        }
    }
}