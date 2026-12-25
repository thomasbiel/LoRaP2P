using CommandLine;
using LoRaP2P.Radio.Waveshare;

namespace LoRaP2P.Console.Commands;

[Verb("status", HelpText = "Show mode and radio profile.")]
internal sealed class StatusVerb : IConsoleVerb
{
    public async Task<CommandOutcome> ExecuteAsync(
        CommandContext context,
        CancellationToken cancellationToken)
    {
        if (context.Waveshare is { } waveshare)
        {
            await context.Output.WriteLineAsync($"Waveshare SX1262; UART: {waveshare.Configuration.PortName}, 9600 8N1.");
            await context.Output.WriteLineAsync(
                $"Profile: {WaveshareConfiguration.FrequencyMhz:F3} MHz; "
                + $"air rate: {WaveshareConfiguration.AirRateBitsPerSecond} bps; power: {waveshare.Configuration.OutputPowerDbm} dBm.");
            return CommandOutcome.Continue;
        }

        var status = await context.Rfm9x.GetStatusAsync(cancellationToken);
        var configuration = status.Configuration;
        await context.Output.WriteLineAsync($"Chip: 0x{status.ChipVersion:X2}; mode: {status.Mode}; IRQ: 0x{status.IrqFlags:X2}");
        
        await context.Output.WriteLineAsync(
            $"Frequency: {configuration.FrequencyHertz / 1_000_000:F3} MHz; "
            + $"SF: {(int)configuration.SpreadingFactor}; "
            + $"BW: {(int)configuration.Bandwidth / 1_000} kHz; "
            + $"power: {configuration.OutputPowerDbm} dBm");
        
        return CommandOutcome.Continue;
    }
}
