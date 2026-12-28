using LoRaP2P.Display.RadioBonnet;

namespace LoRaP2P.Monitor;

internal readonly record struct ScanStatus(double FrequencyHertz, double? LastSnrDb, long PacketsFound, long PacketsValid)
{
    public IReadOnlyList<string> ToDisplayLines()
    {
        var packets = FormattableString.Invariant($"Pkts {this.PacketsFound}/{this.PacketsValid}");
        if (packets.Length > RadioBonnetTextLayout.CharactersPerLine)
        {
            packets = FormattableString.Invariant($"Pkts {this.PacketsFound:0.#E+0}/{this.PacketsValid:0.#E+0}");
        }

        return
        [
            FormattableString.Invariant($"Freq {this.FrequencyHertz / 1_000_000:0.000###} MHz"),
            this.LastSnrDb is { } snr ? FormattableString.Invariant($"SNR {snr:0.##} dB") : "SNR --",
            packets
        ];
    }
}
