using CommandLine;

namespace LoRaP2P.Console.Commands;

[Verb("reset", HelpText = "Reset and reconfigure the radio.")]
internal sealed class ResetVerb : IConsoleVerb
{
    public async Task<CommandOutcome> ExecuteAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (context.Waveshare is { } waveshare)
        {
            await waveshare.ConfigureAsync(cancellationToken);
            await context.Output.WriteLineAsync("Waveshare UART profile reapplied.");
            return CommandOutcome.Continue;
        }

        await context.Rfm9x.ResetAsync(cancellationToken);
        await context.Rfm9x.ProbeAsync(cancellationToken);
        await context.Rfm9x.ConfigureAsync(context.Configuration, cancellationToken);
        await context.Output.WriteLineAsync("Radio reset and configured.");
        return CommandOutcome.Continue;
    }
}
