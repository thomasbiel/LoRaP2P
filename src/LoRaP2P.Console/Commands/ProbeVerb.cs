using CommandLine;

namespace LoRaP2P.Console.Commands;

[Verb("probe", HelpText = "Verify radio communication.")]
internal sealed class ProbeVerb : IConsoleVerb
{
    [Option("firmware", HelpText = "Query the Waveshare module firmware version.")]
    public bool Firmware { get; set; }

    [Option("model", HelpText = "Query the Waveshare module model.")]
    public bool Model { get; set; }

    public async Task<CommandOutcome> ExecuteAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (this.Model || this.Firmware)
        {
            var module = context.Waveshare
                ?? throw new InvalidOperationException("Module information queries require a Waveshare UART module.");
            if (this.Model)
            {
                var model = await module.ReadModuleModelAsync(cancellationToken);
                await context.Output.WriteLineAsync(model is null
                    ? "No model returned by the Waveshare module."
                    : $"Waveshare model: {model}.");
            }

            if (this.Firmware)
            {
                var firmware = await module.ReadFirmwareVersionAsync(cancellationToken);
                await context.Output.WriteLineAsync(firmware is null
                    ? "No firmware version returned by the Waveshare module."
                    : $"Waveshare firmware: {firmware}.");
            }

            return CommandOutcome.Continue;
        }

        if (context.Waveshare is { } waveshare)
        {
            var channel = await waveshare.ProbeAsync(cancellationToken);
            await context.Output.WriteLineAsync($"Waveshare SX1262 UART: OK (channel {channel}).");
            return CommandOutcome.Continue;
        }

        var version = await context.Rfm9x.ProbeAsync(cancellationToken);
        await context.Output.WriteLineAsync($"SX1276 version: 0x{version:X2}");
        return CommandOutcome.Continue;
    }
}
