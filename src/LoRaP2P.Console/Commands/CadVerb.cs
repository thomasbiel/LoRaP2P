using CommandLine;

namespace LoRaP2P.Console.Commands;

[Verb("cad", HelpText = "Count LoRa preamble detections on the configured RFM9x channel.")]
internal sealed class CadVerb : IConsoleVerb
{
    [Value(0, MetaName = "duration-seconds", HelpText = "Observation window in seconds")]
    public double? DurationSeconds { get; set; }

    public async Task<CommandOutcome> ExecuteAsync(CommandContext context, CancellationToken cancellationToken)
    {
        if (context.Waveshare is not null)
        {
            throw new InvalidOperationException("CAD diagnostics require an RFM9x radio.");
        }

        var duration = TimeSpan.FromSeconds(this.DurationSeconds ?? 5);
        var result = await context.Rfm9x.ObserveChannelActivityAsync(duration, cancellationToken);
        await context.Output.WriteLineAsync($"CAD: {result.Detections} detections in {result.Scans} scans.");
        return CommandOutcome.Continue;
    }
}
