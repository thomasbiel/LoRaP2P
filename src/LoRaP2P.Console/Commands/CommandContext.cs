using LoRaP2P.Radio;
using LoRaP2P.Radio.Rfm9x;
using LoRaP2P.Radio.Waveshare;

namespace LoRaP2P.Console.Commands;

internal sealed class CommandContext(
    ILoraRadio radio,
    RadioConfiguration? configuration,
    P2pConsoleSession p2p,
    TextWriter output)
{
    public ILoraRadio Radio { get; } = radio;

    public IRfm9xRadio Rfm9x => (IRfm9xRadio)this.Radio;

    public WaveshareRadio? Waveshare => this.Radio as WaveshareRadio;

    public RadioConfiguration Configuration { get; set; } = configuration ?? new RadioConfiguration();

    public P2pConsoleSession P2p { get; } = p2p;

    public TextWriter Output { get; } = output;
}
