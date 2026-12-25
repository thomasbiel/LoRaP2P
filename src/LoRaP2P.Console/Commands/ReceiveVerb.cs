using CommandLine;

namespace LoRaP2P.Console.Commands;

[Verb("receive", HelpText = "Wait for one packet.")]
internal sealed class ReceiveVerb : IConsoleVerb
{
    [Value(0, MetaName = "timeout-seconds", Required = false, HelpText = "Receive timeout in seconds")]
    public double? TimeoutSeconds { get; set; }

    public async Task<CommandOutcome> ExecuteAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var timeout = TimeSpan.FromSeconds(this.TimeoutSeconds ?? 10);
        var packet = await context.Radio.ReceiveSingleAsync(timeout, cancellationToken);
        if (packet is null)
        {
            await context.Output.WriteLineAsync("Receive timeout.");
            return CommandOutcome.Continue;
        }

        var hex = Convert.ToHexString(packet.Payload);
        var status = packet.IsCrcValid is { } crc
            ? $"RxDone: {hex} | CRC {(crc ? "valid" : "invalid")}"
            : $"Waveshare UART packet: {hex}";
        var rssiOutput = packet.PacketRssiDbm is { } rssi ? $" | RSSI {rssi} dBm" : string.Empty;
        var snrOutput = packet.PacketSnrDb is { } snr ? $" | SNR {snr:F2} dB" : string.Empty;
        await context.Output.WriteLineAsync(status + rssiOutput + snrOutput);

        return CommandOutcome.Continue;
    }
}
