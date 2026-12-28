using System.Globalization;
using CommandLine;
using LoRaP2P.Display.RadioBonnet;
using LoRaP2P.Radio.Rfm9x;
using LoRaP2P.Radio.Rfm9x.Transport;
using LoRaP2P.Radio.Waveshare;

namespace LoRaP2P.Monitor;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture;
        using var shutdown = new CancellationTokenSource();
        
        ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            shutdown.Cancel();
        };

        Console.CancelKeyPress += cancelHandler;
        try
        {
            using var parser = new Parser(settings =>
            {
                settings.CaseSensitive = false;
                settings.HelpWriter = Console.Error;
            });
            return await parser.ParseArguments<StartupOptions>(args).MapResult(
                options => RunAsync(options, shutdown.Token),
                errors => Task.FromResult(errors.All(error => error is HelpRequestedError or VersionRequestedError) ? 0 : 1));
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }

    private static async Task<int> RunAsync(StartupOptions options, CancellationToken cancellationToken)
    {
        try
        {
            var configurationPath = options.ConfigurationPath ?? Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            var settings = await MonitorSettings.LoadAsync(configurationPath, cancellationToken);
            var path = Path.GetFullPath(options.OutputPath);
            
            await using var capture = await CaptureFile.OpenAsync(path, cancellationToken);
            using var display = settings.Hat == MonitorHat.AdafruitRadioBonnet && !options.NoDisplay
                ? new RadioBonnetDisplay()
                : null;
            var scanner = new RadioScanner(
                capture,
                TimeSpan.FromMilliseconds(settings.DwellMilliseconds),
                TimeProvider.System,
                options.Once,
                display is null ? null : status => display.ShowLines(status.ToDisplayLines()));
            await Console.Out.WriteLineAsync($"Scanning with {settings.Hat} for {settings.DwellMilliseconds} ms per profile. Capture file: {path}");
            await Console.Out.WriteLineAsync("Press Ctrl+C to stop.");

            var completedProfiles = settings.Hat == MonitorHat.WaveshareSx1262
                ? await ScanWaveshareAsync(settings.Waveshare, scanner, cancellationToken)
                : await ScanRfm9xAsync(settings.Adafruit, scanner, cancellationToken);
            if (options.Once && !cancellationToken.IsCancellationRequested)
            {
                await Console.Out.WriteLineAsync($"Scan complete. Profiles visited: {completedProfiles}.");
            }

            return 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return 0;
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync(exception.Message);
            return 1;
        }
    }

    private static async Task<long> ScanRfm9xAsync(Rfm9xScanSettings settings, RadioScanner scanner, CancellationToken cancellationToken)
    {
        var configurations = settings.GetConfigurations();
        await using var radio = new Rfm9xRadio(new SystemDeviceRfm9xTransport(settings.Radio));
        await radio.ResetAsync(cancellationToken);
        await radio.ProbeAsync(cancellationToken);
        var steps = configurations.Select(configuration => new ScanStep(
            Rfm9xCaptureProfile.FromConfiguration(configuration),
            token => radio.ConfigureAsync(configuration, token)));
        
        return await scanner.RunAsync(radio, steps, cancellationToken);
    }

    private static async Task<long> ScanWaveshareAsync(WaveshareScanSettings settings, RadioScanner scanner, CancellationToken cancellationToken)
    {
        var profiles = settings.GetProfiles();
        var configuration = settings.Radio;
        await using var radio = new WaveshareRadio(configuration);
        
        var steps = profiles.Select(profile => new ScanStep(
            new WaveshareCaptureProfile(profile.Channel, profile.AirRate, configuration.NetworkId, configuration.Address, configuration.PacketRssiEnabled),
            token => radio.ConfigureAsync(profile.Channel, profile.AirRate, token)));
        
        return await scanner.RunAsync(radio, steps, cancellationToken);
    }

    private sealed class StartupOptions
    {
        [Option('c', "config", HelpText = "Path to the monitor configuration file.")]
        public string? ConfigurationPath { get; set; }

        [Option('o', "output", Default = "lora-capture.json", HelpText = "Path to the JSON capture file.")]
        public string OutputPath { get; set; } = "lora-capture.json";

        [Option("once", HelpText = "Stop after visiting every scan profile once.")]
        public bool Once { get; set; }

        [Option("no-display", HelpText = "Run without the Adafruit Radio Bonnet OLED.")]
        public bool NoDisplay { get; set; }
    }
}
