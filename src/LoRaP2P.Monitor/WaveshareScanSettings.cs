using LoRaP2P.Radio.Waveshare;

namespace LoRaP2P.Monitor;

internal sealed class WaveshareScanSettings
{
    public WaveshareConfiguration Radio { get; init; } = new();
    public int[] Channels { get; init; } =
    [
        .. Enumerable.Range(
                WaveshareConfiguration.MinimumEu868Channel,
                WaveshareConfiguration.MaximumEu868Channel - WaveshareConfiguration.MinimumEu868Channel + 1)
            .Where(channel => channel != WaveshareConfiguration.DefaultChannel)
            .Prepend(WaveshareConfiguration.DefaultChannel)
    ];
    public int[] AirRatesBitsPerSecond { get; init; } =
    [
        .. WaveshareRadio.SupportedAirRatesBitsPerSecond.ToArray()
            .Where(rate => rate != WaveshareConfiguration.AirRateBitsPerSecond)
            .Prepend(WaveshareConfiguration.AirRateBitsPerSecond)
    ];

    public IEnumerable<(byte Channel, int AirRate)> GetProfiles()
    {
        ArgumentOutOfRangeException.ThrowIfZero(this.Channels.Length, nameof(this.Channels));
        ArgumentOutOfRangeException.ThrowIfZero(this.AirRatesBitsPerSecond.Length, nameof(this.AirRatesBitsPerSecond));
        var channels = this.Channels.Distinct().ToArray();
        var rates = this.AirRatesBitsPerSecond.Distinct().ToArray();
        if (channels.Any(channel => channel is < WaveshareConfiguration.MinimumEu868Channel or > WaveshareConfiguration.MaximumEu868Channel))
        {
            throw new ArgumentOutOfRangeException(nameof(this.Channels), "Waveshare EU868 channels must be between 13 and 19.");
        }

        foreach (var rate in rates)
        {
            if (!WaveshareRadio.SupportedAirRatesBitsPerSecond.Contains(rate))
            {
                throw new ArgumentOutOfRangeException(nameof(this.AirRatesBitsPerSecond), rate, "Unsupported Waveshare air rate.");
            }
        }

        return from channel in channels from rate in rates select ((byte)channel, rate);
    }
}