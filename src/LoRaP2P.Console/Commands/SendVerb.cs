using CommandLine;

namespace LoRaP2P.Console.Commands;

[Verb("send", HelpText = "Transmit a UTF-8 or hexadecimal payload.")]
internal sealed class SendVerb : IConsoleVerb
{
    [Value(0, MetaName = "format", Required = true, HelpText = "text or hex")]
    public string Format { get; set; } = string.Empty;

    [Value(1, MetaName = "value", Required = true, Min = 1, HelpText = "Payload value")]
    public IEnumerable<string> PayloadParts { get; set; } = [];

    public async Task<CommandOutcome> ExecuteAsync(CommandContext context, CancellationToken cancellationToken)
    {
        var payload = CommandPayloadParser.Parse(this.Format, this.PayloadParts);

        var result = await context.Radio.TransmitAsync(payload, cancellationToken);
        var status = result.TimeOnAir is { } airtime
            ? $"TxDone: {payload.Length} bytes, time-on-air {airtime.TotalMilliseconds:F1} ms."
            : $"Waveshare UART write complete: {payload.Length} payload bytes.";
        await context.Output.WriteLineAsync(status);
        return CommandOutcome.Continue;
    }
}
